using System;
using System.Drawing;
using System.Windows.Forms;
namespace Genesis {
 static class Program {
  [STAThread] static void Main(string[] args) { Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); if(args.Length>0 && args[0]=="--apply-update") { Updater.Apply(args); return; } if(args.Length>0 && args[0]=="--parameter-probe"){ParameterProbe.Run(args);return;} if(args.Length>0 && args[0]=="--parameter-list"){ParameterViewer.Run(args);return;} if(args.Length>0 && args[0]=="--constituents"){ConstituentProbe.Run(args);return;} if(args.Length>0 && args[0]=="--parameter-write"){ParameterWriter.Run(args);return;} if(args.Length>0 && args[0]=="--pick"){SelectionProbe.Run(args);return;} if(args.Length>0 && args[0]=="--create-point"){PointCommand.Run(args);return;} if(args.Length>0 && args[0]=="--points-inspect"){PointInspector.Run(args);return;} if(args.Length>0 && args[0]=="--frames"){FrameCommand.Run(args);return;} Application.Run(new MainForm()); }
 }
 sealed class MainForm : Form {
  readonly TopSolidConnector api = new TopSolidConnector();
  readonly TextBox log = new TextBox { Multiline=true, ReadOnly=true, ScrollBars=ScrollBars.Both, Dock=DockStyle.Fill, Font=new Font("Consolas",10), WordWrap=false };
  readonly TextBox progId = new TextBox { Text="TopSolid.Application", Width=220 };
  readonly CheckBox activate = new CheckBox { Text="Autoriser le démarrage COM", AutoSize=true };
  readonly Label status = new Label { Text="Déconnecté", AutoSize=true, Padding=new Padding(8) };
  public MainForm() {
   Text="Idéo Genesis "+typeof(Program).Assembly.GetName().Version.ToString(3); Width=1000; Height=650;
   var top=new FlowLayoutPanel { Dock=DockStyle.Top, AutoSize=true, Padding=new Padding(10), WrapContents=true };
   top.Controls.Add(new Label { Text="ProgID COM :", AutoSize=true, Padding=new Padding(0,6,0,0) }); top.Controls.Add(progId); top.Controls.Add(activate);
   Add(top,"Connexion",()=>api.Connect(progId.Text.Trim(),activate.Checked));
   Add(top,"Déconnexion",()=>{api.Disconnect();return "Déconnecté (TopSolid reste ouvert).";});
   Add(top,"Version",api.Version); Add(top,"Document actif",api.ActiveDocument); Add(top,"Documents",api.Documents);
   var probe=new Button {Text="Paramètres",AutoSize=true};top.Controls.Add(probe);
   probe.Click+=(s,e)=>{
    if(!api.Connected){Write("Connectez TopSolid d'abord.");return;}
    top.Enabled=false;
    try{using(var viewer=new ParameterViewer(progId.Text.Trim(),activate.Checked,api.ActiveDocument(),Write))viewer.ShowDialog(this);}
    catch(Exception ex){Write(ex.ToString());}
    finally{if(!IsDisposed)top.Enabled=true;}
   };
   Add(top,"Composants",api.ComponentInventory);
   var createPoint=new Button{Text="Créer un point",AutoSize=true};top.Controls.Add(createPoint);
   createPoint.Click+=async(s,e)=>{if(!api.Connected){Write("Connectez TopSolid d’abord.");return;}top.Enabled=false;try{await PointCommand.Start(this,api,progId.Text.Trim(),activate.Checked,Write);}catch(Exception ex){Write(ex.ToString());}finally{if(!IsDisposed)top.Enabled=true;}};
   var inspect=new Button{Text="Lister les points / affichage",AutoSize=true};top.Controls.Add(inspect);
   inspect.Click+=async(s,e)=>{if(!api.Connected){Write("Connectez TopSolid d’abord.");return;}top.Enabled=false;try{await PointInspector.Start(this,api,progId.Text.Trim(),activate.Checked,Write);}catch(Exception ex){Write(ex.ToString());}finally{if(!IsDisposed)top.Enabled=true;}};
   foreach(bool create in new[]{true,false}){
    bool mode=create;var frame=new Button{Text=mode?"Créer un repère":"Lister les repères",AutoSize=true};top.Controls.Add(frame);
    frame.Click+=async(s,e)=>{if(!api.Connected){Write("Connectez TopSolid d'abord.");return;}top.Enabled=false;try{await FrameCommand.Start(this,api,progId.Text.Trim(),activate.Checked,mode,Write);}catch(Exception ex){Write(ex.ToString());}finally{if(!IsDisposed)top.Enabled=true;}};
   }
   foreach(string kind in new[]{"Element","Parameter"}){
    string mode=kind;
    var pick=new Button{Text=mode=="Element"?"Désigner un élément":"Désigner un paramètre",AutoSize=true};top.Controls.Add(pick);
    pick.Click+=(s,e)=>{if(!api.Connected){Write("Connectez TopSolid d'abord.");return;}try{using(var dialog=new SelectionProbe(progId.Text.Trim(),activate.Checked,api.ActiveDocument(),mode,Write))dialog.ShowDialog(this);}catch(Exception ex){Write(ex.ToString());}};
   }
   var constituent=new Button{Text="Constituants (diagnostic)",AutoSize=true};top.Controls.Add(constituent);
   constituent.Click+=async(s,e)=>{if(!api.Connected){Write("Connectez TopSolid d’abord.");return;}top.Enabled=false;try{await ConstituentProbe.Start(progId.Text.Trim(),activate.Checked,api.ActiveDocument(),Write);}catch(Exception ex){Write(ex.ToString());}finally{if(!IsDisposed)top.Enabled=true;}};
   Add(top,"Recalculer",()=>{if(MessageBox.Show(this,"Recalculer le document actif dans TopSolid ?","Recalcul",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return "Annulé.";return api.RegenerateActive();});
   var update=new Button { Text="Rechercher les mises à jour", AutoSize=true }; top.Controls.Add(update);
   update.Click+=async(s,e)=>{update.Enabled=false;try { await Updater.Check(this,Write); } catch(Exception ex){Write(ex.ToString());} finally{update.Enabled=true;}};
   top.Controls.Add(status); Controls.Add(log); Controls.Add(top); FormClosed+=(s,e)=>api.Dispose();
   Write("Genesis prêt. Cible : TopSolid V6.22. Architecture du processus : "+(Environment.Is64BitProcess?"64 bits":"32 bits"));
  }
  void Add(FlowLayoutPanel panel,string title,Func<string> fn) {
   var b=new Button{Text=title,AutoSize=true}; panel.Controls.Add(b); b.Click+=(s,e)=>{
    var watch=System.Diagnostics.Stopwatch.StartNew(); Write("> "+title);
    try { Write(fn()); } catch(Exception ex){Write(ex.ToString());}
    finally{status.Text=api.Connected?"Connecté":"Déconnecté"; Write($"Durée : {watch.ElapsedMilliseconds} ms");}
   };
  }
  void Write(string text){log.AppendText($"[{DateTime.Now:HH:mm:ss}] {text}"+Environment.NewLine);}
 }
}