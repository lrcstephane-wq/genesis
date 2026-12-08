using System;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Globalization;
namespace Genesis {
 public sealed partial class TopSolidConnector {
  internal void InspectPoints(string expected,string id,Action<string> log){
   Check();object doc=null,points=null;
   try{
    if(!string.Equals(ActiveDocument(),expected,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Document actif différent.");
    doc=app.ActiveDocument;
    string unit=Convert.ToString(((dynamic)doc).ProgramUnitLength);
    points=ComDesign.Get(doc,"IDocumentDesign","Points");
    int count=Convert.ToInt32(((dynamic)points).Count);
    log("Points : "+count+" ; unité API : "+unit+" ; niveau courant : "+Try(()=>((dynamic)doc).CurrentLevel));
    log("SynchronizeAuto : "+Try(()=>app.SynchronizeAuto));
    bool found=false;
    for(int i=1;i<=count;i++){
     object point=null;
     try{
      point=((dynamic)points).Item(i);
      string identifier=Try(()=>ComDesign.Get(point,"IElement","Identifier"));
      string name=Try(()=>ComDesign.Get(point,"IElement","NameOrIdentifier"));
      log(identifier+" | "+name+" | XYZ : "+Try(()=>ComDesign.Get(point,"IPoint","X"))+", "+Try(()=>ComDesign.Get(point,"IPoint","Y"))+", "+Try(()=>ComDesign.Get(point,"IPoint","Z"))+" "+unit+" | niveau "+Try(()=>ComDesign.Get(point,"IElement","Level"))+" | couche "+Try(()=>ComDesign.Get(point,"IElement","Layer"))+" | masqué "+Try(()=>ComDesign.Get(point,"IElement","Blanked"))+" | visible "+Try(()=>ComDesign.Get(point,"IElement","Visible")));
      if(id.Length>0&&(name==id||identifier==id||"@"+identifier==id)){
       if(found)throw new InvalidOperationException("Identifiant non unique.");
       if(!string.Equals(ActiveDocument(),expected,StringComparison.OrdinalIgnoreCase)||!string.Equals(CurrentDocumentName(),expected,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Document actif ou courant changé.");
       found=true;ComDesign.Get(point,"IElement","Blanked",4,false);app.Synchronize();
       log("Point "+id+" : masqué = "+Try(()=>ComDesign.Get(point,"IElement","Blanked"))+" ; visible = "+Try(()=>ComDesign.Get(point,"IElement","Visible")));
      }
     }finally{Release(point);}
    }
    if(id.Length>0&&!found)throw new InvalidOperationException("Point introuvable : "+id);
    if(id.Length==0){app.Synchronize();log("Synchronisation graphique effectuée.");}
   }finally{Release(points);Release(doc);}
  }
 }
 internal static class PointInspector {
  static string Q(string s)=>"\""+s+"\"";
  internal static async Task Start(Form owner,TopSolidConnector api,string prog,bool activation,Action<string> log){
   string doc=api.ActiveDocument(),id="";
   using(var form=new Form{Text="Points — diagnostic et affichage",Width=570,Height=210,StartPosition=FormStartPosition.CenterParent}){
    var field=new TextBox{Dock=DockStyle.Top};
    var note=new Label{Dock=DockStyle.Top,Height=75,Text="Laisser vide pour lister les points et synchroniser l'affichage.\nPour démasquer un seul point, saisir son identifiant (ex. @897). Les niveaux et couches ne sont pas modifiés."};
    var ok=new Button{Text="Exécuter",Dock=DockStyle.Bottom,DialogResult=DialogResult.OK};
    form.Controls.Add(field);form.Controls.Add(note);form.Controls.Add(ok);form.AcceptButton=ok;
    if(form.ShowDialog(owner)!=DialogResult.OK)return;id=field.Text.Trim();
   }
   if(id.Length>0){int n;if(!id.StartsWith("@")||!int.TryParse(id.Substring(1),out n)||n<=0)throw new ArgumentException("Identifiant attendu : @ suivi d'un entier.");if(MessageBox.Show(owner,"Démasquer uniquement "+id+" dans "+doc+" ?","Genesis",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;}
   string dir=Path.Combine(Path.GetTempPath(),"GenesisPoints-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);string path=Path.Combine(dir,"log.txt");
   try{using(var p=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--points-inspect "+Q(prog)+" "+Q(path)+" "+(activation?"1":"0")+" "+Q(doc)+" "+Q(id)){UseShellExecute=false,CreateNoWindow=true})){
    int seen=0;var sw=Stopwatch.StartNew();
    try{while(true){await Task.Delay(250);if(File.Exists(path)){try{var lines=File.ReadAllLines(path);while(seen<lines.Length){log(lines[seen++]);sw.Restart();}}catch(IOException){}}
     if(p.HasExited){log("Diagnostic points terminé : code "+p.ExitCode);break;}
     if(sw.Elapsed.TotalSeconds>30){p.Kill();log("Délai dépassé : contrôler TopSolid avant de réessayer.");break;}
    }}finally{if(!p.HasExited)try{p.Kill();}catch{}}
   }}finally{try{Directory.Delete(dir,true);}catch{}}
  }
  internal static void Run(string[] args){
   if(args.Length!=6){Environment.ExitCode=1;return;}
   Action<string> log=s=>File.AppendAllText(args[2],s.Replace("\r"," ").Replace("\n"," ")+Environment.NewLine);
   try{using(var api=new TopSolidConnector()){api.Connect(args[1],args[3]=="1");api.InspectPoints(args[4],args[5],log);}}
   catch(Exception ex){log(ex.Message+" [0x"+ex.HResult.ToString("X8")+"]");Environment.ExitCode=1;}
  }
 }
}