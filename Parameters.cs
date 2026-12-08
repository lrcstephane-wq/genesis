using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
namespace Genesis {
 public sealed class ParameterRow {
  public int Index {get;set;}
  public string Name {get;set;}
  public double Value {get;set;}
  public double Nominal {get;set;}
  public string Unit {get;set;}
  public bool Modifiable {get;set;}
  public int UnitType {get;set;}
  public string Error {get;set;}
  public bool CanEdit => string.IsNullOrEmpty(Error) && Modifiable && (UnitType==0 || UnitType==2);
 }
 public sealed partial class TopSolidConnector {
  public ParameterSession OpenParameters() {
   Check(); object doc=app.ActiveDocument;
   if(doc==null)throw new InvalidOperationException("Aucun document actif.");
   try { return new ParameterSession(doc); }
   catch { Release(doc); throw; }
  }
  public string RegenerateActive() {
   Check(); object doc=app.ActiveDocument;
   if(doc==null)throw new InvalidOperationException("Aucun document actif.");
   try { ((dynamic)doc).Regenerate(); return "Recalcul demandé pour "+((dynamic)doc).FullName; }
   finally { Release(doc); }
  }
 }
 public sealed class ParameterSession : IDisposable {
  object doc, parameters;
  public string DocumentName {get;}
  public ParameterSession(object document) {
   doc=document; DocumentName=Convert.ToString(((dynamic)doc).FullName);
   try { parameters=ComDesign.GetParameters(doc); }
   catch(Exception ex) { throw new InvalidOperationException("Impossible d'accéder à IDocumentDesign.Parameters. Ouvrez un fichier .top. L'interface COM IDocumentDesign : "+ex.Message+" (HRESULT 0x"+ex.HResult.ToString("X8")+")",ex); }
  }
  static void Release(object obj) { if(obj!=null && Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj); }
  ParameterRow Read(int index, dynamic p) {
   var r=new ParameterRow{Index=index};
   object elem=null;
   try {
    elem=p.Element; r.Name=Convert.ToString(((dynamic)elem).Name);
    r.UnitType=Convert.ToInt32(p.UnitType); r.Modifiable=Convert.ToBoolean(p.Modifiable);
    r.Nominal=Convert.ToDouble(p.NominalValue);
    if(r.UnitType==2){r.Unit="mm";r.Value=Convert.ToDouble(p.GetConvertedValue("mm")); }
    else if(r.UnitType==0){r.Unit="";r.Value=Convert.ToDouble(p.Value);}
    else {r.Unit="unité programme (type "+r.UnitType+")";r.Value=Convert.ToDouble(p.Value);}
   } catch(Exception ex){r.Error=ex.Message;}
   finally {Release(elem);}
   return r;
  }
  public List<ParameterRow> ReadAll() {
   var rows=new List<ParameterRow>(); int n=Convert.ToInt32(((dynamic)parameters).Count);
   for(int i=1;i<=n;i++){object p=null;try {p=((dynamic)parameters).Item(i);rows.Add(Read(i,p));}
    catch(Exception ex){rows.Add(new ParameterRow{Index=i,Error=ex.Message});}finally{Release(p);}}
   return rows;
  }
  public string Change(ParameterRow expected,double value) {
   if(!expected.CanEdit || double.IsNaN(value)||double.IsInfinity(value))throw new InvalidOperationException("Valeur ou paramètre non modifiable.");
   object p=((dynamic)parameters).Item(expected.Index);
   try {
    var now=Read(expected.Index,p);
    if(!now.CanEdit || now.Name!=expected.Name || now.UnitType!=expected.UnitType || now.Value!=expected.Value || now.Nominal!=expected.Nominal)
      throw new InvalidOperationException("Le paramètre a changé depuis la lecture. Actualisez la liste.");
    if(string.IsNullOrWhiteSpace(now.Name))throw new InvalidOperationException("Paramètre sans nom : modification désactivée.");
    if(now.UnitType==2)((dynamic)p).SetConvertedValue(value,"mm");
    else ((dynamic)p).NominalValue=value;
    return "Paramètre "+now.Name+" : "+now.Value+" -> "+value+" "+now.Unit+" (recalcul manuel si nécessaire)";
   }finally{Release(p);}
  }
  public void Dispose(){Release(parameters);parameters=null;Release(doc);doc=null;}
 }
}