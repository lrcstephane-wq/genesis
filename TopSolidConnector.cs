using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
namespace Genesis {
 public sealed partial class TopSolidConnector : IDisposable {
  private dynamic app;
  public bool Connected => app != null;
  public string Connect(string progId, bool allowActivation) {
   Disconnect();
   try { app = Marshal.GetActiveObject(progId); }
   catch(COMException) when(allowActivation) {
    var type = Type.GetTypeFromProgID(progId, true);
    app = Activator.CreateInstance(type);
   }
   try { return Version(); } catch { Disconnect(); throw; }
  }
  void Check() { if(!Connected) throw new InvalidOperationException("Connectez TopSolid d'abord."); }
  public string Version() { Check(); int v = Convert.ToInt32(app.Version); return $"V{v/100000}.{v/1000%100}.{v%1000} ({v})"; }
  public string ActiveDocument() { Check(); object doc = app.ActiveDocument; if(doc == null) return "Aucun document actif."; try { return Convert.ToString(((dynamic)doc).FullName); } finally { Release(doc); } }
  public string Documents() { Check(); object docs = app.Documents; try {
   dynamic collection = docs; int count = Convert.ToInt32(collection.Count);
   var lines = new List<string> { $"{count} document(s) chargé(s)" };
   for(int i=1;i<=count;i++) { object doc = collection.Item(i); try { lines.Add($"{i}: {((dynamic)doc).FullName}"); } finally { Release(doc); } }
   return string.Join(Environment.NewLine, lines);
  } finally { Release(docs); } }
  static void Release(object obj) { if(obj != null && Marshal.IsComObject(obj)) Marshal.ReleaseComObject(obj); }
  public void Disconnect() { object old=app; app=null; Release(old); }
  public void Dispose() => Disconnect();
 }
}