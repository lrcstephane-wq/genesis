using System;
using System.Globalization;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace Genesis {
 public sealed partial class TopSolidConnector {
  public string CurrentDocumentName(){
   Check();object doc=app.CurrentDocument;
   if(doc==null)throw new InvalidOperationException("Aucun document courant.");
   try{return Convert.ToString(((dynamic)doc).FullName);}finally{Release(doc);}
  }
  public string CreatePoint(string expected,double x,double y,double z,Action<string> log,string name=""){
   Check();object doc=null,points=null,point=null;
   try{
    if(!string.Equals(ActiveDocument(),expected,StringComparison.OrdinalIgnoreCase)||!string.Equals(CurrentDocumentName(),expected,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Le document actif et le document courant doivent correspondre à la cible.");
    doc=app.CurrentDocument;
    string unit=Convert.ToString(((dynamic)doc).ProgramUnitLength).Trim().ToLowerInvariant();
    double factor=unit=="m"?0.001:unit=="mm"?1:throw new InvalidOperationException("Unité API non prise en charge : "+unit);
    points=ComDesign.Get(doc,"IDocumentDesign","Points");
    int before=Convert.ToInt32(((dynamic)points).Count);
    log("Points avant : "+before+" ; unité API : "+unit);
    if(!string.Equals(CurrentDocumentName(),expected,StringComparison.OrdinalIgnoreCase)||!string.Equals(ActiveDocument(),expected,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Document changé.");
    log("Appel IPoints.AddBasic : "+(x*factor).ToString("R",CultureInfo.InvariantCulture)+", "+(y*factor).ToString("R",CultureInfo.InvariantCulture)+", "+(z*factor).ToString("R",CultureInfo.InvariantCulture)+" "+unit);
    point=((dynamic)points).AddBasic(x*factor,y*factor,z*factor);
    if(point==null)throw new InvalidOperationException("Aucun point retourné ; contrôler TopSolid avant de réessayer.");
    log("Point retourné : "+Try(()=>ComDesign.Get(point,"IElement","NameOrIdentifier")));
    if(!string.IsNullOrWhiteSpace(name)){try{ComDesign.Get(point,"IElement","Name",4,name);log("Nom relu : "+ComDesign.Get(point,"IElement","Name"));}catch(Exception ex){log("Point créé, nom non confirmé : "+ex.Message);}}
    try{ComDesign.Get(point,"IElement","Blanked",4,false);app.Synchronize();log("Synchronisation effectuée. Visible : "+Try(()=>ComDesign.Get(point,"IElement","Visible"))+" ; niveau : "+Try(()=>ComDesign.Get(point,"IElement","Level")));}catch(Exception ex){log("Point créé, affichage non confirmé : "+ex.Message);}
    int after=Convert.ToInt32(((dynamic)points).Count);
    return "Points après : "+after+" ; création demandée, contrôler la géométrie. Aucune sauvegarde.";
   }finally{Release(point);Release(points);Release(doc);}
  }
 }
 internal static class PointCommand {
  static string Q(string s)=>"\""+s+"\"";
  static string N(double n)=>n.ToString("R",CultureInfo.InvariantCulture);
  public static async Task Start(Form owner,TopSolidConnector api,string prog,bool activation,Action<string> log){
   string doc=api.ActiveDocument();
   if(!string.Equals(doc,api.CurrentDocumentName(),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Activez le document courant avant de créer un point.");
   double[] xyz=new double[3];string name="";
   using(var form=new Form{Text="Créer un point — coordonnées en mm",Width=570,Height=290,StartPosition=FormStartPosition.CenterParent}){
    var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=6,Padding=new Padding(12)};
    layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,100));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
    var fields=new TextBox[3];
    for(int i=0;i<3;i++){layout.Controls.Add(new Label{Text="XYZ"[i]+" (mm)",AutoSize=true},0,i);fields[i]=new TextBox{Text=i==0?"100":"0",Dock=DockStyle.Fill};layout.Controls.Add(fields[i],1,i);}
    var nameBox=new TextBox{Dock=DockStyle.Fill};layout.Controls.Add(new Label{Text="Nom (facultatif)",AutoSize=true},0,3);layout.Controls.Add(nameBox,1,3);
    var target=new Label{Text=doc,AutoEllipsis=true,Dock=DockStyle.Fill};layout.Controls.Add(target,0,4);layout.SetColumnSpan(target,2);
    var ok=new Button{Text="Créer",AutoSize=true};layout.Controls.Add(ok,1,5);form.Controls.Add(layout);form.AcceptButton=ok;
    ok.Click+=(s,e)=>{for(int i=0;i<3;i++){if((!double.TryParse(fields[i].Text,NumberStyles.Float,CultureInfo.CurrentCulture,out xyz[i])&&!double.TryParse(fields[i].Text,NumberStyles.Float,CultureInfo.InvariantCulture,out xyz[i]))||double.IsNaN(xyz[i])||double.IsInfinity(xyz[i])){MessageBox.Show(form,"Coordonnée invalide.");return;}}if(nameBox.Text.IndexOfAny(new[]{'"','\\','\r','\n'})>=0){MessageBox.Show(form,"Nom invalide.");return;}name=nameBox.Text.Trim();form.DialogResult=DialogResult.OK;};
    if(form.ShowDialog(owner)!=DialogResult.OK)return;
   }
   if(MessageBox.Show(owner,"Créer un point ("+string.Join(" ; ",Array.ConvertAll(xyz,N))+") mm dans :\n"+doc+"\nUtilisez un document de test.","Genesis",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
   string dir=Path.Combine(Path.GetTempPath(),"GenesisPoint-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);string path=Path.Combine(dir,"log.txt");
   try{using(var worker=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--create-point "+Q(prog)+" "+Q(path)+" "+(activation?"1":"0")+" "+Q(doc)+" "+N(xyz[0])+" "+N(xyz[1])+" "+N(xyz[2])+" "+Q(name)){UseShellExecute=false,CreateNoWindow=true})){
    int seen=0;var sw=Stopwatch.StartNew();
    try{while(true){await Task.Delay(250);if(File.Exists(path)){try{var lines=File.ReadAllLines(path);while(seen<lines.Length){log(lines[seen++]);sw.Restart();}}catch(IOException){}}
     if(worker.HasExited){log("Création point terminée : code "+worker.ExitCode);break;}
     if(sw.Elapsed.TotalSeconds>30){worker.Kill();log("Délai dépassé : résultat indéterminé. Vérifier TopSolid avant de réessayer.");break;}
    }}finally{if(!worker.HasExited)try{worker.Kill();}catch{}}
   }}finally{try{Directory.Delete(dir,true);}catch{}}
  }
  internal static void Run(string[] args){
   if(args.Length!=9){Environment.ExitCode=1;return;}
   Action<string> log=s=>File.AppendAllText(args[2],s.Replace("\r"," ").Replace("\n"," ")+Environment.NewLine);
   try{using(var api=new TopSolidConnector()){log("Connexion COM...");api.Connect(args[1],args[3]=="1");log(api.CreatePoint(args[4],double.Parse(args[5],CultureInfo.InvariantCulture),double.Parse(args[6],CultureInfo.InvariantCulture),double.Parse(args[7],CultureInfo.InvariantCulture),log,args[8]));}}
   catch(Exception ex){log("Création non confirmée : "+ex.Message+" [0x"+ex.HResult.ToString("X8")+"]. Vérifier TopSolid.");Environment.ExitCode=1;}
  }
 }
}