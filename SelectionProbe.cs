using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace Genesis {
 internal sealed class SelectionProbe:Form {
  readonly Timer timer=new Timer{Interval=300};
  readonly TextBox output=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false};
  readonly Action<string> log;Process worker;string dir,path;int seen;bool finished;
  readonly Label status=new Label{Dock=DockStyle.Top,Height=55,Text="Basculez dans TopSolid et désignez l'élément demandé. Annulez dans TopSolid avant de fermer cette fenêtre."};
  static string Q(string s)=>"\""+s+"\"";
  public SelectionProbe(string prog,bool activation,string doc,string mode,Action<string> logger){
   log=logger;Text="Genesis — Sélection dans TopSolid";Width=800;Height=450;StartPosition=FormStartPosition.CenterParent;
   Controls.Add(output);Controls.Add(status);
   var close=new Button{Dock=DockStyle.Bottom,Text="Fermer après annulation dans TopSolid",Height=36};Controls.Add(close);close.Click+=(s,e)=>Close();
   Shown+=(s,e)=>{
    try{dir=Path.Combine(Path.GetTempPath(),"GenesisPick-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);path=Path.Combine(dir,"log.txt");
     worker=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--pick "+Q(prog)+" "+Q(path)+" "+(activation?"1":"0")+" "+Q(doc)+" "+mode){UseShellExecute=false,CreateNoWindow=true});timer.Start();
    }catch(Exception ex){Append(ex.ToString());finished=true;}
   };
   timer.Tick+=(s,e)=>Poll();
   FormClosing+=(s,e)=>{if(worker!=null&&!worker.HasExited&&!finished){if(MessageBox.Show(this,"La demande COM peut encore être active dans TopSolid. Avez-vous annulé la sélection dans TopSolid ?","Genesis",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes){e.Cancel=true;return;}try{worker.Kill();}catch{}}timer.Stop();worker?.Dispose();if(dir!=null)try{Directory.Delete(dir,true);}catch{}};
  }
  void Append(string s){output.AppendText(s+Environment.NewLine);log(s);}
  void Poll(){try{
   if(File.Exists(path)){try{var lines=File.ReadAllLines(path);while(seen<lines.Length)Append(lines[seen++]);}catch(IOException){}}
   if(worker.HasExited){finished=true;timer.Stop();status.Text="Sélection terminée — code "+worker.ExitCode;Append(status.Text);}
  }catch(Exception ex){Append(ex.Message);timer.Stop();}}
  internal static void Run(string[] args){
   if(args.Length!=6){Environment.ExitCode=1;return;}
   Action<string> log=s=>File.AppendAllText(args[2],s.Replace("\r"," ").Replace("\n"," ")+Environment.NewLine);
   try{using(var api=new TopSolidConnector()){log("Connexion COM...");api.Connect(args[1],args[3]=="1");api.Pick(args[4],args[5],log);}}
   catch(Exception ex){log(ex.Message+" [0x"+ex.HResult.ToString("X8")+"]");Environment.ExitCode=1;}
  }
 }
 public sealed partial class TopSolidConnector {
  internal void Pick(string expected,string mode,Action<string> log){
   Check();if(!string.Equals(ActiveDocument(),expected,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Document actif différent.");
   object asks=null,chosen=null;
   try{
    asks=app.Asks;dynamic a=asks;
    string old=Convert.ToString(a.Question);
    try{
     if(mode=="Parameter"){a.Question="Genesis : désignez un paramètre (ou annulez)";log("En attente dans TopSolid : paramètre");dynamic result=null;var answer=a.AskParameter(out result);chosen=result;log("Réponse API : "+answer);}
     else if(mode=="Element"){a.Question="Genesis : désignez un élément (ou annulez)";log("En attente dans TopSolid : élément");dynamic result=null;var answer=a.AskElement(out result);chosen=result;log("Réponse API : "+answer);}
     else throw new ArgumentException("Mode inconnu.");
    }finally{try{a.Question=old;}catch{}}
    if(chosen==null){log("Aucun objet retourné.");return;}
    log("Identifiant : "+Try(()=>ComDesign.Get(chosen,"IElement","Identifier")));
    log("Nom : "+Try(()=>ComDesign.Get(chosen,"IElement","NameOrIdentifier")));
    log("Désignation : "+Try(()=>ComDesign.Get(chosen,"IElement","Designation")));
    log("Visibilité : "+Try(()=>ComDesign.Get(chosen,"IElement","Visible")));
    if(mode=="Parameter"){log("Valeur brute : "+Try(()=>ComDesign.Get(chosen,"IParameter","Value")));log("Type unité : "+Try(()=>ComDesign.Get(chosen,"IParameter","UnitType")));}
    else {log("Code composant (si applicable) : "+Try(()=>ComDesign.Get(chosen,"IComponent","Code")));log("Variante (si applicable) : "+Try(()=>ComDesign.Get(chosen,"IComponent","Variant")));}
   }finally{Release(chosen);Release(asks);}
  }
 }
}