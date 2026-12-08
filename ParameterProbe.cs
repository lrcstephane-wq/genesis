using System;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
namespace Genesis {
 internal static class ParameterProbe {
  static string Quote(string s) => "\""+s+"\"";
  internal static async Task Start(string progId,bool allowActivation,string expectedDocument,Action<string> log){
   string dir=Path.Combine(Path.GetTempPath(),"GenesisProbe-"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(dir);string path=Path.Combine(dir,"probe.txt");
   log("Diagnostic isolé : 1 paramètre, maximum 30 secondes. Aucune modification.");
   using(var process=Process.Start(new ProcessStartInfo(System.Windows.Forms.Application.ExecutablePath,"--parameter-probe "+Quote(progId)+" "+Quote(path)+" "+(allowActivation?"1":"0")+" "+Quote(expectedDocument)){UseShellExecute=false,CreateNoWindow=true})){
    int seen=0;var watch=Stopwatch.StartNew();
    try{
     while(true){
      await Task.Delay(350);
      if(File.Exists(path)){
       string[] lines=null;try{lines=File.ReadAllLines(path);}catch(IOException){}
       if(lines!=null)while(seen<lines.Length)log(lines[seen++]);
      }
      if(process.HasExited){log("Diagnostic terminé (code "+process.ExitCode+").");break;}
      if(watch.Elapsed.TotalSeconds>=30){process.Kill();await Task.Run(()=>process.WaitForExit(3000));log("Délai dépassé : processus Genesis de diagnostic arrêté, TopSolid non arrêté.");break;}
     }
    }finally{if(!process.HasExited)try{process.Kill();}catch{}}
   }
   try{Directory.Delete(dir,true);}catch{}
  }
  internal static void Run(string[] args){
   if(args.Length!=5)return;
   string path=args[2];
   Action<string> log=s=>File.AppendAllText(path,s.Replace("\r"," ").Replace("\n"," ")+Environment.NewLine);
   try{
    using(var api=new TopSolidConnector()){
     log("Connexion COM (activation autorisée : "+(args[3]=="1")+")...");
     log(api.Connect(args[1],args[3]=="1"));
     string actual=api.ActiveDocument();log("Document actif : "+actual);
     if(!string.Equals(actual,args[4],StringComparison.OrdinalIgnoreCase)){log("Document différent de celui attendu. Diagnostic annulé sans modification.");Environment.ExitCode=2;return;}
     log("Accès à la collection...");
     using(var session=api.OpenParameters()){
      log("Document : "+session.DocumentName);
      if(!string.Equals(session.DocumentName,args[4],StringComparison.OrdinalIgnoreCase)){log("Document changé. Diagnostic annulé.");Environment.ExitCode=2;return;}
      log("Lecture Count...");int count=session.Count;log("Nombre : "+count);
      if(count==0)return;
      log("Lecture Item(1)...");object item=session.GetItem(1);
      try{
       Read(log,"IParameter.Value",()=>ComDesign.Get(item,"IParameter","Value"));
       Read(log,"IElement.NameOrIdentifier",()=>ComDesign.Get(item,"IElement","NameOrIdentifier"));
       Read(log,"IParameter.UnitType",()=>ComDesign.Get(item,"IParameter","UnitType"));
       Read(log,"IParameter.Modifiable",()=>ComDesign.Get(item,"IParameter","Modifiable"));
      }finally{if(item!=null&&Marshal.IsComObject(item))Marshal.ReleaseComObject(item);}
     }
    }
   }catch(Exception ex){log("Erreur : "+ex.ToString());Environment.ExitCode=1;}
  }
  static void Read(Action<string> log,string name,Func<object> fn){
   log("Début "+name);
   var sw=Stopwatch.StartNew();
   try{log(name+" = "+Convert.ToString(fn())+" ("+sw.ElapsedMilliseconds+" ms)");}
   catch(Exception ex){log(name+" : "+ex.Message+" [0x"+ex.HResult.ToString("X8")+"]");}
  }
 }
}