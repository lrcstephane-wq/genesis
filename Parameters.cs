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
  public bool CanEdit => false; // Read-only until COM parameter access is validated.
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
   var errors=new List<string>();
   try {r.Name=Convert.ToString(ComDesign.Get(p,"IElement","NameOrIdentifier"));} catch(Exception ex){errors.Add("Nom: "+ex.Message+" [0x"+ex.HResult.ToString("X8")+"]");}
   try {r.UnitType=Convert.ToInt32(ComDesign.Get(p,"IParameter","UnitType"));} catch(Exception ex){errors.Add("Type: "+ex.Message);}
   try {r.Modifiable=Convert.ToBoolean(ComDesign.Get(p,"IParameter","Modifiable"));} catch(Exception ex){errors.Add("Modifiable: "+ex.Message);}
   try {r.Nominal=Convert.ToDouble(ComDesign.Get(p,"IParameter","NominalValue"));} catch(Exception ex){errors.Add("Nominal: "+ex.Message);}
   try {
    r.Value=Convert.ToDouble(ComDesign.Get(p,"IParameter","Value"));
    r.Unit=r.UnitType==2?"mm":r.UnitType==0?"":"unité programme (type "+r.UnitType+")";
    if(r.UnitType==2)r.Value*=1000;
   }catch(Exception ex){r.Value=double.NaN;errors.Add("Valeur: "+ex.Message);}
   r.Error=string.Join(" | ",errors);
   return r;
  }
  public string LengthUnit {
   get {
    try {return Convert.ToString(((dynamic)doc).ProgramUnitLength).Trim().ToLowerInvariant();}
    catch {try{return Convert.ToString(ComDesign.Get(doc,"IDocument","ProgramUnitLength")).Trim().ToLowerInvariant();}catch{return "";}}
   }
  }
  public int Count => Convert.ToInt32(((dynamic)parameters).Count);
  public object GetItem(int index) => ((dynamic)parameters).Item(index);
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