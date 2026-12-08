using System;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Collections.Generic;
namespace Genesis {
 public sealed class ParameterSnapshot {
  public int Index {get;set;}
  public string Name {get;set;}
  public string Designation {get;set;}
  public string DisplayValue {get;set;}
  public string Value {get;set;}
  public string UnitType {get;set;}
  public string Modifiable {get;set;}
  public string Error {get;set;}
 }
 internal sealed class ParameterViewer:Form {
  readonly string progId,document; readonly bool activation; readonly Action<string> log;
  readonly DataGridView grid=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
  readonly Label status=new Label{AutoSize=true,Text="Prêt"};
  readonly Button start=new Button{Text="Lire",AutoSize=true},stop=new Button{Text="Arrêter",AutoSize=true,Enabled=false};
  readonly NumericUpDown limit=new NumericUpDown{Minimum=1,Maximum=10000,Value=10000,Width=85};
  readonly Timer timer=new Timer{Interval=250};
  Process worker;string directory,path;int seen;DateTime lastProgress;readonly JavaScriptSerializer json=new JavaScriptSerializer();
  public ParameterViewer(string progId,bool activation,string document,Action<string> log){
   this.progId=progId;this.activation=activation;this.document=document;this.log=log;
   Text="Paramètres du document — "+document;Width=1100;Height=650;StartPosition=FormStartPosition.CenterParent;
   foreach(var title in new[]{"N°","Identifiant / nom","Désignation","Valeur affichée","Valeur brute","Type unité","Modifiable","Diagnostic"})grid.Columns.Add("C"+grid.Columns.Count,title);
   var bar=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,Padding=new Padding(8)};
   bar.Controls.Add(new Label{Text="Nombre maximum :",AutoSize=true});bar.Controls.Add(limit);bar.Controls.Add(start);bar.Controls.Add(stop);bar.Controls.Add(status);
   var note=new Label{Dock=DockStyle.Bottom,Height=34,Text="Lecture seule. Longueurs converties en mm ; autres unités brutes API. Les paramètres pilotes par composant restent à identifier.",Padding=new Padding(8)};
   Controls.Add(grid);Controls.Add(bar);Controls.Add(note);
   start.Click+=(s,e)=>BeginRead();stop.Click+=(s,e)=>EndRead("Lecture interrompue.");timer.Tick+=(s,e)=>Poll();Shown+=(s,e)=>BeginRead();FormClosing+=(s,e)=>EndRead("Fermeture de la lecture.");
  }
  static string Q(string value)=>"\""+value+"\"";
  void BeginRead(){
   if(worker!=null)return;
   try{
    grid.Rows.Clear();seen=0;directory=Path.Combine(Path.GetTempPath(),"GenesisList-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);path=Path.Combine(directory,"rows.jsonl");
    worker=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--parameter-list "+Q(progId)+" "+Q(path)+" "+(activation?"1":"0")+" "+Q(document)+" "+limit.Value.ToString(CultureInfo.InvariantCulture)){UseShellExecute=false,CreateNoWindow=true});
    lastProgress=DateTime.UtcNow;start.Enabled=false;limit.Enabled=false;stop.Enabled=true;status.Text="Connexion...";timer.Start();
   }catch(Exception ex){EndRead(ex.Message);}
  }
  void Poll(){
   try{
    if(File.Exists(path)){
     string[] lines;try{lines=File.ReadAllLines(path);}catch(IOException){return;}
     while(seen<lines.Length){
      var line=lines[seen];
      if(line.StartsWith("#")){status.Text=line.Substring(1);log(status.Text);}
      else{
       ParameterSnapshot row;try{row=json.Deserialize<ParameterSnapshot>(line);}catch(ArgumentException){break;}catch(InvalidOperationException){break;}
       grid.Rows.Add(row.Index,row.Name,row.Designation,row.DisplayValue,row.Value,row.UnitType,row.Modifiable,row.Error);status.Text=grid.Rows.Count+" ligne(s) reçue(s)";
      }
      seen++;lastProgress=DateTime.UtcNow;
     }
    }
    if(worker.HasExited){EndRead("Lecture terminée — "+grid.Rows.Count+" ligne(s), code "+worker.ExitCode+".");return;}
    if((DateTime.UtcNow-lastProgress).TotalSeconds>30)EndRead("Aucune progression depuis 30 s : diagnostic arrêté.");
   }catch(Exception ex){EndRead(ex.Message);}
  }
  void EndRead(string message){
   timer.Stop();if(worker!=null){try{if(!worker.HasExited)worker.Kill();}catch{}worker.Dispose();worker=null;}
   start.Enabled=true;limit.Enabled=true;stop.Enabled=false;status.Text=message;log(message);
   if(directory!=null)try{Directory.Delete(directory,true);}catch{}
  }
  internal static void Run(string[] args){
   if(args.Length!=6)return;
   string path=args[2];var serializer=new JavaScriptSerializer();
   Action<string> write=s=>File.AppendAllText(path,s.Replace("\r"," ").Replace("\n"," ")+Environment.NewLine);
   try{
    using(var api=new TopSolidConnector()){
     write("#Connexion COM...");api.Connect(args[1],args[3]=="1");
     if(!string.Equals(api.ActiveDocument(),args[4],StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Document actif différent : lecture annulée.");
     using(var session=api.OpenParameters()){
      if(!string.Equals(session.DocumentName,args[4],StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Document changé.");
      int count=session.Count;int max=Math.Min(count,int.Parse(args[5],CultureInfo.InvariantCulture));write("#"+count+" paramètres disponibles ; lecture des "+max+" premiers.");
      for(int i=1;i<=max;i++){
       write("#Lecture "+i+"/"+max);
       var row=new ParameterSnapshot{Index=i};var errors=new List<string>();object item=null;
       try{
        item=session.GetItem(i);
        row.Name=Read(item,"IElement","NameOrIdentifier",errors);
        row.Designation=Read(item,"IElement","Designation",errors);
        row.Value=Read(item,"IParameter","Value",errors);
        row.UnitType=Read(item,"IParameter","UnitType",errors);
        row.Modifiable=Read(item,"IParameter","Modifiable",errors);
        double number;row.DisplayValue=row.UnitType=="2"&&double.TryParse(row.Value,NumberStyles.Float,CultureInfo.InvariantCulture,out number)?(number*1000).ToString("G12",CultureInfo.CurrentCulture)+" mm":row.Value;
       }catch(Exception ex){errors.Add(ex.Message);}
       finally{if(item!=null&&Marshal.IsComObject(item))Marshal.ReleaseComObject(item);}
       row.Error=string.Join(" | ",errors);write(serializer.Serialize(row));
      }
     }
    }
   }catch(Exception ex){write("#Erreur : "+ex.Message);Environment.ExitCode=1;}
  }
  static string Read(object item,string iface,string name,List<string> errors){
   try{return Convert.ToString(ComDesign.Get(item,iface,name),CultureInfo.InvariantCulture);}
   catch(Exception ex){errors.Add(name+": "+ex.Message+" [0x"+ex.HResult.ToString("X8")+"]");return "";}
  }
 }
}