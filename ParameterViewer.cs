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
  public string Nominal {get;set;}
  public string LengthUnit {get;set;}
  public string DisplayValue {get;set;}
  public string Value {get;set;}
  public string UnitType {get;set;}
  public string Modifiable {get;set;}
  public string Error {get;set;}
 }
 internal sealed class ParameterViewer:Form {
  readonly string progId,document; readonly bool activation; readonly Action<string> log;
  readonly DataGridView grid=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
  readonly Label status=new Label{AutoSize=true,Text="Prêt"};
  readonly Button start=new Button{Text="Lire",AutoSize=true},stop=new Button{Text="Arrêter",AutoSize=true,Enabled=false};
  readonly NumericUpDown limit=new NumericUpDown{Minimum=1,Maximum=10000,Value=10000,Width=85};
  readonly Timer timer=new Timer{Interval=250};
  readonly Button edit=new Button{Text="Modifier la sélection",AutoSize=true,Enabled=false};
  bool writing,complete;
  Process worker;string directory,path;int seen;DateTime lastProgress;readonly JavaScriptSerializer json=new JavaScriptSerializer();
  public ParameterViewer(string progId,bool activation,string document,Action<string> log){
   this.progId=progId;this.activation=activation;this.document=document;this.log=log;
   Text="Paramètres du document — "+document;Width=1100;Height=650;StartPosition=FormStartPosition.CenterParent;
   foreach(var title in new[]{"N°","Identifiant / nom","Désignation","Valeur affichée","Valeur brute","Type unité","Modifiable","Diagnostic"})grid.Columns.Add("C"+grid.Columns.Count,title);
   var bar=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,Padding=new Padding(8)};
   bar.Controls.Add(new Label{Text="Nombre maximum :",AutoSize=true});bar.Controls.Add(limit);bar.Controls.Add(start);bar.Controls.Add(stop);bar.Controls.Add(edit);bar.Controls.Add(status);grid.Columns[2].FillWeight=260;
   var note=new Label{Dock=DockStyle.Bottom,Height=34,Text="Modification expérimentale : tester sur une copie. Longueurs en mm si unité programme vérifiée. Aucune sauvegarde ni recalcul automatique.",Padding=new Padding(8)};
   Controls.Add(grid);Controls.Add(bar);Controls.Add(note);
   edit.Click+=(s,e)=>BeginWrite();grid.SelectionChanged+=(s,e)=>UpdateEdit();start.Click+=(s,e)=>BeginRead();stop.Click+=(s,e)=>EndRead("Lecture interrompue.");timer.Tick+=(s,e)=>Poll();Shown+=(s,e)=>BeginRead();FormClosing+=(s,e)=>{if(writing&&worker!=null){e.Cancel=true;return;}EndRead("Fermeture de la lecture.");};
  }
  static string Q(string value)=>"\""+value+"\"";
  void BeginRead(){
   if(worker!=null)return;
   complete=false;writing=false;UpdateEdit();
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
       int ri=grid.Rows.Add(row.Index,row.Name,row.Designation,row.DisplayValue,row.Value,row.UnitType,row.Modifiable,row.Error);grid.Rows[ri].Tag=row;status.Text=grid.Rows.Count+" ligne(s) reçue(s)";
      }
      seen++;lastProgress=DateTime.UtcNow;
     }
    }
    if(worker.HasExited){int code=worker.ExitCode;bool wasWriting=writing;complete=!wasWriting&&code==0;EndRead(wasWriting?(code==0?"Écriture terminée. Relisez la liste puis contrôlez TopSolid.":"Écriture non confirmée. Relisez le document avant toute nouvelle tentative."):"Lecture terminée — "+grid.Rows.Count+" ligne(s), code "+code+".");return;}
    if((DateTime.UtcNow-lastProgress).TotalSeconds>30)EndRead(writing?"Délai dépassé : résultat de l’écriture indéterminé. Vérifier TopSolid, ne pas réessayer automatiquement.":"Aucune progression depuis 30 s : diagnostic arrêté.");
   }catch(Exception ex){EndRead(ex.Message);}
  }
  void EndRead(string message){
   timer.Stop();if(worker!=null){try{if(!worker.HasExited)worker.Kill();}catch{}worker.Dispose();worker=null;}
   writing=false;start.Enabled=true;limit.Enabled=true;stop.Enabled=false;status.Text=message;log(message);UpdateEdit();
   if(directory!=null)try{Directory.Delete(directory,true);}catch{}
  }
  ParameterSnapshot Selected()=>grid.CurrentRow?.Tag as ParameterSnapshot;
  void UpdateEdit(){edit.Enabled=complete&&worker==null&&ParameterWriter.Eligible(Selected());}
  void BeginWrite(){
   var row=Selected();if(!complete||worker!=null||!ParameterWriter.Eligible(row))return;
   double nominal=double.Parse(row.Nominal,CultureInfo.InvariantCulture);
   double factor=row.UnitType=="2"&&row.LengthUnit=="m"?1000:1;
   using(var dialog=new Form{Text="Modifier "+row.Name+" — "+row.Designation,Width=580,Height=230,StartPosition=FormStartPosition.CenterParent}){
    var box=new TextBox{Dock=DockStyle.Top,Text=(nominal*factor).ToString("G12",CultureInfo.CurrentCulture)};
    var info=new Label{Dock=DockStyle.Top,Height=90,Text=document+"\n"+row.Name+" — "+row.Designation+"\nNouvelle valeur nominale "+(row.UnitType=="2"?"(mm)":"(sans unité)")+" — utiliser une copie du meuble."};
    var ok=new Button{Text="Confirmer la modification",Dock=DockStyle.Bottom,DialogResult=DialogResult.OK};
    dialog.Controls.Add(box);dialog.Controls.Add(info);dialog.Controls.Add(ok);dialog.AcceptButton=ok;
    if(dialog.ShowDialog(this)!=DialogResult.OK)return;
    double number;if(!double.TryParse(box.Text,NumberStyles.Float,CultureInfo.CurrentCulture,out number)&&!double.TryParse(box.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out number)){MessageBox.Show(this,"Valeur invalide.");return;}
    if(double.IsNaN(number)||double.IsInfinity(number)){MessageBox.Show(this,"Valeur invalide.");return;}
    if(MessageBox.Show(this,row.Name+" — "+row.Designation+"\nNominal : "+(nominal*factor)+" -> "+number+"\nConfirmer ? Aucune sauvegarde automatique.","Genesis",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
    try{
     complete=false;writing=true;UpdateEdit();seen=0;directory=Path.Combine(Path.GetTempPath(),"GenesisWrite-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);path=Path.Combine(directory,"rows.jsonl");
     string request=Path.Combine(directory,"request.json");File.WriteAllText(request,json.Serialize(new ParameterWriteRequest{Snapshot=row,NewNominal=number/factor}));
     worker=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--parameter-write "+Q(progId)+" "+Q(path)+" "+(activation?"1":"0")+" "+Q(document)+" "+Q(request)){UseShellExecute=false,CreateNoWindow=true});
     lastProgress=DateTime.UtcNow;start.Enabled=false;limit.Enabled=false;stop.Enabled=false;status.Text="Écriture...";timer.Start();
    }catch(Exception ex){EndRead(ex.Message);}
   }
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
      string unit=session.LengthUnit;write("#Unité programme du document : "+(string.IsNullOrEmpty(unit)?"non vérifiée — écriture des longueurs désactivée":unit));int count=session.Count;int max=Math.Min(count,int.Parse(args[5],CultureInfo.InvariantCulture));write("#"+count+" paramètres disponibles ; lecture des "+max+" premiers.");
      for(int i=1;i<=max;i++){
       write("#Lecture "+i+"/"+max);
       var row=new ParameterSnapshot{Index=i,LengthUnit=unit};var errors=new List<string>();object item=null;
       try{
        item=session.GetItem(i);
        row.Name=Read(item,"IElement","NameOrIdentifier",errors);
        row.Designation=Read(item,"IElement","Designation",errors);
        row.Value=Read(item,"IParameter","Value",errors);
        row.UnitType=Read(item,"IParameter","UnitType",errors);
        if(row.UnitType=="0"||row.UnitType=="2"){var nominalErrors=new List<string>();row.Nominal=Read(item,"IParameter","NominalValue",nominalErrors);if(nominalErrors.Count>0)errors.Add("Écriture indisponible : "+string.Join(" | ",nominalErrors));}
        row.Modifiable=Read(item,"IParameter","Modifiable",errors);
        double number;row.DisplayValue=row.UnitType=="2"&&unit=="m"&&double.TryParse(row.Value,NumberStyles.Float,CultureInfo.InvariantCulture,out number)?(number*1000).ToString("G12",CultureInfo.CurrentCulture)+" mm":row.UnitType=="2"?row.Value+" "+(string.IsNullOrEmpty(unit)?"(unité non vérifiée)":unit):row.Value;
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