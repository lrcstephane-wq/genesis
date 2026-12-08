using System;
using System.Collections.Generic;
namespace Genesis {
 public sealed partial class TopSolidConnector {
  public string ComponentInventory(){
   Check();object doc=app.ActiveDocument,collection=null;
   if(doc==null)throw new InvalidOperationException("Aucun document actif.");
   var lines=new List<string>();
   try {
    collection=ComDesign.Get(doc,"IDocumentDesign","Components");
    int count=Convert.ToInt32(((dynamic)collection).Count);
    lines.Add(count+" composant(s) dans "+((dynamic)doc).FullName);
    for(int i=1;i<=count;i++){
     object item=null,template=null;
     try {
      item=((dynamic)collection).Item(i);
      string name=Try(()=>ComDesign.Get(item,"IElement","NameOrIdentifier"));
      string code=Try(()=>ComDesign.Get(item,"IComponent","Code"));
      string variant=Try(()=>ComDesign.Get(item,"IComponent","Variant"));
      string source=Try(()=>{template=ComDesign.Get(item,"IComponent","TemplateDocument");return ((dynamic)template).FullName;});
      lines.Add(i+": "+name+" | Code: "+code+" | Variante: "+variant+" | Source: "+source);
     }catch(Exception ex){lines.Add(i+": "+ex.Message);}finally{Release(template);Release(item);}
    }
    return string.Join(Environment.NewLine,lines);
   }finally{Release(collection);Release(doc);}
  }
  static string Try(Func<object> read){try{return Convert.ToString(read());}catch(Exception ex){return "[Erreur: "+ex.Message+" 0x"+ex.HResult.ToString("X8")+"]";}}
 }
}