using System;
using System.IO;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
namespace Genesis {
 public sealed class ParameterWriteRequest {
  public ParameterSnapshot Snapshot {get;set;}
  public double NewNominal {get;set;}
 }
 internal static class ParameterWriter {
  internal static bool Eligible(ParameterSnapshot r){
   double nominal,actual;int id;
   return r!=null&&string.IsNullOrEmpty(r.Error)&&!string.IsNullOrWhiteSpace(r.Designation)&&!r.Designation.Trim().StartsWith("_")&&r.Name!=null&&r.Name.StartsWith("@")&&int.TryParse(r.Name.Substring(1),out id)&&id>0&&r.Modifiable=="True"&&(r.UnitType=="0"||(r.UnitType=="2"&&(r.LengthUnit=="m"||r.LengthUnit=="mm")))&&double.TryParse(r.Nominal,NumberStyles.Float,CultureInfo.InvariantCulture,out nominal)&&double.TryParse(r.Value,NumberStyles.Float,CultureInfo.InvariantCulture,out actual)&&!double.IsNaN(nominal)&&!double.IsInfinity(nominal)&&!double.IsNaN(actual)&&!double.IsInfinity(actual);
  }
  static string S(object item,string iface,string name)=>Convert.ToString(ComDesign.Get(item,iface,name),CultureInfo.InvariantCulture);
  internal static void Run(string[] args){
   if(args.Length!=6){Environment.ExitCode=1;return;}
   Action<string> log=s=>File.AppendAllText(args[2],"#"+s.Replace("\r"," ").Replace("\n"," ")+Environment.NewLine);
   bool attempted=false;
   try{
    var req=new JavaScriptSerializer().Deserialize<ParameterWriteRequest>(File.ReadAllText(args[5]));var r=req.Snapshot;
    if(!Eligible(r)||double.IsNaN(req.NewNominal)||double.IsInfinity(req.NewNominal))throw new InvalidOperationException("Paramètre ou valeur non admissible.");
    using(var api=new TopSolidConnector()){
     log("Connexion COM...");api.Connect(args[1],args[3]=="1");
     if(!string.Equals(api.ActiveDocument(),args[4],StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Document actif différent.");
     using(var session=api.OpenParameters()){
      if(!string.Equals(session.DocumentName,args[4],StringComparison.OrdinalIgnoreCase)||(r.UnitType=="2"&&session.LengthUnit!=r.LengthUnit)||r.Index<1||r.Index>session.Count)throw new InvalidOperationException("Document, unités ou index modifiés.");
      object item=session.GetItem(r.Index);
      try{
       log("Vérification de "+r.Name+"...");
       if(S(item,"IElement","NameOrIdentifier")!=r.Name||S(item,"IElement","Designation")!=r.Designation||S(item,"IParameter","UnitType")!=r.UnitType||S(item,"IParameter","Modifiable")!="True"||S(item,"IParameter","NominalValue")!=r.Nominal||S(item,"IParameter","Value")!=r.Value)throw new InvalidOperationException("Le paramètre a changé depuis la lecture. Actualisez la liste.");
       if(!string.Equals(api.ActiveDocument(),args[4],StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Document actif changé.");
       log("Écriture IParameter.NominalValue : "+r.Nominal+" -> "+req.NewNominal.ToString("R",CultureInfo.InvariantCulture));
       attempted=true;ComDesign.Get(item,"IParameter","NominalValue",4,req.NewNominal);
       double after=Convert.ToDouble(ComDesign.Get(item,"IParameter","NominalValue"),CultureInfo.InvariantCulture);
       log("Nominal relu : "+after.ToString("R",CultureInfo.InvariantCulture));
       log("Valeur effective relue : "+S(item,"IParameter","Value"));
       if(Math.Abs(after-req.NewNominal)>1e-10*Math.Max(1,Math.Abs(req.NewNominal)))throw new InvalidOperationException("Valeur nominale différente de la demande.");
       log("Écriture nominale confirmée. Recalcul manuel si nécessaire ; aucune sauvegarde.");
      }finally{if(item!=null&&Marshal.IsComObject(item))Marshal.ReleaseComObject(item);}
     }
    }
   }catch(Exception ex){log((attempted?"Écriture tentée, résultat à vérifier : ":"Aucune écriture lancée : ")+ex.Message+" [0x"+ex.HResult.ToString("X8")+"]");Environment.ExitCode=1;}
  }
 }
}