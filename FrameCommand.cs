using System;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace Genesis {
 public sealed partial class TopSolidConnector {
  internal void Frames(string expected,string mode,double[] a,string name,Action<string> log){
   Check();object doc=null,frames=null,frame=null,current=null,absolute=null;
   try{
    if(!string.Equals(ActiveDocument(),expected,StringComparison.OrdinalIgnoreCase)||!string.Equals(CurrentDocumentName(),expected,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Document actif et courant différents.");
    doc=app.CurrentDocument;frames=ComDesign.Get(doc,"IDocumentDesign","CoordinateSystems");
    current=ComDesign.Get(doc,"IDocumentDesign","CurrentCoordinateSystem");
    absolute=ComDesign.Get(doc,"IDocumentDesign","AbsoluteCoordinateSystem");
    string currentId=Convert.ToString(ComDesign.Get(current,"IElement","NameOrIdentifier"));
    string absoluteId=Convert.ToString(ComDesign.Get(absolute,"IElement","NameOrIdentifier"));
    log("Repère courant : "+currentId+" ; absolu : "+absoluteId);
    int before=Convert.ToInt32(((dynamic)frames).Count);log("Repères : "+before);
    if(mode=="list"){
     for(int i=1;i<=before;i++){object item=null;try{item=((dynamic)frames).Item(i);log(i+" | "+Try(()=>ComDesign.Get(item,"IElement","NameOrIdentifier"))+" | Courant : "+Try(()=>ComDesign.Get(item,"ICoordinateSystem","Current"))+" | Visible : "+Try(()=>ComDesign.Get(item,"IElement","Visible")));}finally{Release(item);}}
     return;
    }
    if(mode!="create"||a.Length!=6||Array.Exists(a,n=>double.IsNaN(n)||double.IsInfinity(n)))throw new ArgumentException("Coordonnées invalides.");
    // Coordinates are expressed relative to the current coordinate system.
    if(!string.Equals(currentId,absoluteId,StringComparison.Ordinal))throw new InvalidOperationException("Activez le repère absolu dans TopSolid avant la création.");
    string unit=Convert.ToString(((dynamic)doc).ProgramUnitLength).Trim().ToLowerInvariant();
    double f=unit=="m"?0.001:unit=="mm"?1:throw new InvalidOperationException("Unité non prise en charge : "+unit);
    // Rz * Ry * Rx; rotations about fixed X, Y, Z in that order.
    double rx=a[3]*Math.PI/180,ry=a[4]*Math.PI/180,rz=a[5]*Math.PI/180;
    double cx=Math.Cos(rx),sx=Math.Sin(rx),cy=Math.Cos(ry),sy=Math.Sin(ry),cz=Math.Cos(rz),sz=Math.Sin(rz);
    double xx=cz*cy,xy=sz*cy,xz=-sy,yx=cz*sy*sx-sz*cx,yy=sz*sy*sx+cz*cx,yz=cy*sx;
    if(!string.Equals(ActiveDocument(),expected,StringComparison.OrdinalIgnoreCase)||!string.Equals(CurrentDocumentName(),expected,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Document changé.");
    object checkFrame=ComDesign.Get(doc,"IDocumentDesign","CurrentCoordinateSystem");
    try{if(Convert.ToString(ComDesign.Get(checkFrame,"IElement","NameOrIdentifier"))!=absoluteId)throw new InvalidOperationException("Repère courant changé.");}finally{Release(checkFrame);}
    log("AddBasic : origine "+a[0]+", "+a[1]+", "+a[2]+" mm ; axes X="+xx+","+xy+","+xz+" ; Y="+yx+","+yy+","+yz);
    frame=((dynamic)frames).AddBasic(a[0]*f,a[1]*f,a[2]*f,xx,xy,xz,yx,yy,yz);
    if(frame==null)throw new InvalidOperationException("Aucun repère retourné. Vérifier TopSolid.");
    log("Repère créé : "+Try(()=>ComDesign.Get(frame,"IElement","NameOrIdentifier")));
    if(!string.IsNullOrWhiteSpace(name)){try{ComDesign.Get(frame,"IElement","Name",4,name);log("Nom relu : "+ComDesign.Get(frame,"IElement","Name"));}catch(Exception ex){log("Nommage non confirmé : "+ex.Message);}}
    try{ComDesign.Get(frame,"IElement","Blanked",4,false);app.Synchronize();log("Visible : "+Try(()=>ComDesign.Get(frame,"IElement","Visible")));}catch(Exception ex){log("Affichage non confirmé : "+ex.Message);}
    log("Repères après : "+Convert.ToInt32(((dynamic)frames).Count)+" ; aucune sauvegarde.");
   }finally{Release(frame);Release(absolute);Release(current);Release(frames);Release(doc);}
  }
 }
 internal static class FrameCommand {
  static string Q(string s)=>"\""+s+"\"";
  static string N(double n)=>n.ToString("R",CultureInfo.InvariantCulture);
  public static async Task Start(Form owner,TopSolidConnector api,string prog,bool activation,bool create,Action<string> log){
   string doc=api.ActiveDocument(),name="";double[] a=new double[6];
   if(create){
    using(var form=new Form{Text="Créer un repère — relatif au repère absolu",Width=600,Height=390,StartPosition=FormStartPosition.CenterParent}){
     var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=9,Padding=new Padding(12)};
     layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
     string[] labels={"Origine X (mm)","Origine Y (mm)","Origine Z (mm)","Rotation X (°)","Rotation Y (°)","Rotation Z (°)"};
     var fields=new TextBox[6];for(int i=0;i<6;i++){layout.Controls.Add(new Label{Text=labels[i],AutoSize=true},0,i);fields[i]=new TextBox{Text="0",Dock=DockStyle.Fill};layout.Controls.Add(fields[i],1,i);}
     var nb=new TextBox{Dock=DockStyle.Fill};layout.Controls.Add(new Label{Text="Nom facultatif",AutoSize=true},0,6);layout.Controls.Add(nb,1,6);
     var note=new Label{Text="Rotations successives X, Y, Z autour des axes fixes. Le repère absolu doit être courant.",AutoSize=true};layout.Controls.Add(note,0,7);layout.SetColumnSpan(note,2);
     var ok=new Button{Text="Créer",AutoSize=true};layout.Controls.Add(ok,1,8);form.Controls.Add(layout);form.AcceptButton=ok;
     ok.Click+=(s,e)=>{for(int i=0;i<6;i++){if((!double.TryParse(fields[i].Text,NumberStyles.Float,CultureInfo.CurrentCulture,out a[i])&&!double.TryParse(fields[i].Text,NumberStyles.Float,CultureInfo.InvariantCulture,out a[i]))||double.IsNaN(a[i])||double.IsInfinity(a[i])){MessageBox.Show(form,"Valeur invalide.");return;}}name=nb.Text.Trim();if(name.IndexOfAny(new[]{'"','\\','\r','\n'})>=0){MessageBox.Show(form,"Nom invalide.");return;}form.DialogResult=DialogResult.OK;};
     if(form.ShowDialog(owner)!=DialogResult.OK)return;
    }
    if(MessageBox.Show(owner,"Créer ce repère dans "+doc+" ?\nAucune sauvegarde automatique.","Genesis",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
   }
   string dir=Path.Combine(Path.GetTempPath(),"GenesisFrame-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);string path=Path.Combine(dir,"log.txt");
   try{using(var worker=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--frames "+Q(prog)+" "+Q(path)+" "+(activation?"1":"0")+" "+Q(doc)+" "+(create?"create":"list")+" "+Q(name)+" "+string.Join(" ",Array.ConvertAll(a,N))){UseShellExecute=false,CreateNoWindow=true})){
    int seen=0;var sw=Stopwatch.StartNew();
    try{while(true){await Task.Delay(250);if(File.Exists(path)){try{var lines=File.ReadAllLines(path);while(seen<lines.Length){log(lines[seen++]);sw.Restart();}}catch(IOException){}}
     if(worker.HasExited){log("Commande repères terminée : code "+worker.ExitCode);break;}
     if(sw.Elapsed.TotalSeconds>30){worker.Kill();log("Délai dépassé : contrôler TopSolid avant de réessayer.");break;}
    }}finally{if(!worker.HasExited)try{worker.Kill();}catch{}}
   }}finally{try{Directory.Delete(dir,true);}catch{}}
  }
  internal static void Run(string[] args){
   if(args.Length!=13){Environment.ExitCode=1;return;}
   Action<string> log=s=>File.AppendAllText(args[2],s.Replace("\r"," ").Replace("\n"," ")+Environment.NewLine);
   try{double[] a=new double[6];for(int i=0;i<6;i++)a[i]=double.Parse(args[7+i],CultureInfo.InvariantCulture);using(var api=new TopSolidConnector()){api.Connect(args[1],args[3]=="1");api.Frames(args[4],args[5],a,args[6],log);}}
   catch(Exception ex){log("Commande non confirmée : "+ex.Message+" [0x"+ex.HResult.ToString("X8")+"]");Environment.ExitCode=1;}
  }
 }
}