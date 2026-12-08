using System;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
namespace Genesis {
 internal static class ConstituentProbe {
  static string Q(string s)=>"\""+s+"\"";
  internal static async Task Start(string progId,bool activation,string doc,Action<string> log){
   string dir=Path.Combine(Path.GetTempPath(),"GenesisConstituents-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);string path=Path.Combine(dir,"log.txt");
   try{using(var p=Process.Start(new ProcessStartInfo(System.Windows.Forms.Application.ExecutablePath,"--constituents "+Q(progId)+" "+Q(path)+" "+(activation?"1":"0")+" "+Q(doc)){UseShellExecute=false,CreateNoWindow=true})){
    int seen=0;var sw=Stopwatch.StartNew();
    try{while(true){await Task.Delay(300);if(File.Exists(path)){try{var lines=File.ReadAllLines(path);while(seen<lines.Length){log(lines[seen++]);sw.Restart();}}catch(IOException){}}
     if(p.HasExited){log("Diagnostic constituants terminé, code "+p.ExitCode);break;}
     if(sw.Elapsed.TotalSeconds>30){p.Kill();log("Diagnostic arrêté après 30 s sans progression.");break;}
    }}finally{if(!p.HasExited)try{p.Kill();}catch{}}
   }}finally{try{Directory.Delete(dir,true);}catch{}}
  }
  internal static void Run(string[] args){
   if(args.Length!=5)return;
   Action<string> log=s=>File.AppendAllText(args[2],s.Replace("\r"," ").Replace("\n"," ")+Environment.NewLine);
   try{using(var api=new TopSolidConnector()){log("Connexion COM...");api.Connect(args[1],args[3]=="1");api.ProbeConstituents(args[4],log);}}
   catch(Exception ex){log(ex.ToString());Environment.ExitCode=1;}
  }
 }
 public sealed partial class TopSolidConnector {
  internal void ProbeConstituents(string expected,Action<string> log){
   Check();object doc=app.ActiveDocument,collection=null;
   try{
    if(doc==null||!string.Equals(Convert.ToString(((dynamic)doc).FullName),expected,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Document actif différent.");
    collection=ComDesign.Get(doc,"IDocumentDesign","Components");int count=Convert.ToInt32(((dynamic)collection).Count);
    for(int i=1;i<=Math.Min(count,10);i++){
     object item=null;
     try{
      item=((dynamic)collection).Item(i);log("Composant "+ComDesign.Get(item,"IElement","NameOrIdentifier")+" : GetConstituents()");
      object result=ComDesign.Get(item,"IElement","GetConstituents",1);
      var array=result as Array;
      if(array==null){log("Type de retour : "+result.GetType().FullName);Release(result);continue;}
      log("Constituants : "+array.Length);int n=0;
      foreach(object child in array){
       try{if(n++<100){string id=Try(()=>ComDesign.Get(child,"IElement","NameOrIdentifier"));string designation=Try(()=>ComDesign.Get(child,"IElement","Designation"));log("  "+id+" | "+designation);}}
       finally{Release(child);}
      }
     }catch(Exception ex){log("Erreur composant "+i+" : "+ex.Message);}
     finally{Release(item);}
    }
   }finally{Release(collection);Release(doc);}
  }
 }
}