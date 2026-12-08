using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Collections;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.IO.Compression;
using System.Globalization;
namespace Genesis {
 static class Updater {
  public static async Task Check(Form owner, Action<string> log) {
   ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
   using(var client=new HttpClient()) {
    client.DefaultRequestHeaders.UserAgent.ParseAdd("Ideo-Genesis/0.2.1");
    log("Recherche de mise à jour...");
    var response=await client.GetAsync("https://api.github.com/repos/lrcstephane-wq/genesis/releases/latest");
    if(response.StatusCode==HttpStatusCode.NotFound){log("Aucune release publiée.");return;}
    response.EnsureSuccessStatusCode();
    var release=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(await response.Content.ReadAsStringAsync());
    var tag=Convert.ToString(release["tag_name"]); Version latest;
    if(!Version.TryParse(tag.TrimStart('v'),out latest))throw new InvalidOperationException("Version de release invalide : "+tag);
    var current=typeof(Updater).Assembly.GetName().Version;
    if(latest<=new Version(current.Major,current.Minor,current.Build)){log("Genesis est à jour.");return;}
    if(MessageBox.Show(owner,"Installer Genesis "+latest+" ?","Mise à jour",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    string url=null;
    foreach(var item in (IEnumerable)release["assets"]) {
     var asset=(Dictionary<string,object>)item;
     if(Convert.ToString(asset["name"])=="Genesis.zip")url=Convert.ToString(asset["browser_download_url"]);
    }
    if(url==null || !url.StartsWith("https://github.com/lrcstephane-wq/genesis/releases/download/",StringComparison.Ordinal))throw new InvalidOperationException("Archive officielle introuvable.");
    var target=Application.ExecutablePath;
    var probe=Path.Combine(Path.GetDirectoryName(target),".genesis-"+Guid.NewGuid().ToString("N"));
    File.WriteAllText(probe,"");File.Delete(probe);
    var temp=Path.Combine(Path.GetTempPath(),"Genesis-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
    var zip=Path.Combine(temp,"Genesis.zip");
    log("Téléchargement de "+tag+"...");
    File.WriteAllBytes(zip,await client.GetByteArrayAsync(url));
    var stage=Path.Combine(temp,"stage");ZipFile.ExtractToDirectory(zip,stage);
    var source=Path.Combine(stage,"Genesis.exe");
    if(!File.Exists(source))throw new InvalidOperationException("Genesis.exe absent de l'archive.");
    var version=FileVersionInfo.GetVersionInfo(source);
    if(version.FileMajorPart!=latest.Major||version.FileMinorPart!=latest.Minor||version.FileBuildPart!=latest.Build)throw new InvalidOperationException("Version du fichier inattendue.");
    var helper=Path.Combine(temp,"GenesisUpdate.exe");File.Copy(target,helper);
    log("Installation et redémarrage...");
    Process.Start(new ProcessStartInfo(helper,"--apply-update "+Process.GetCurrentProcess().Id+" "+Quote(source)+" "+Quote(target)){UseShellExecute=false,WorkingDirectory=temp});
    Application.Exit();
   }
  }
  static string Quote(string s) { return "\""+s+"\""; }
  public static void Apply(string[] args) {
   string target=null,backup=null;bool replaced=false;
   try {
    if(args.Length!=4)throw new ArgumentException("Arguments de mise à jour invalides.");
    int pid=int.Parse(args[1],CultureInfo.InvariantCulture);string source=Path.GetFullPath(args[2]);target=Path.GetFullPath(args[3]);
    if(!string.Equals(Path.GetFileName(target),"Genesis.exe",StringComparison.OrdinalIgnoreCase)||!string.Equals(Path.GetFileName(source),"Genesis.exe",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Chemin de mise à jour invalide.");
    Process old=null;try {old=Process.GetProcessById(pid);}catch(ArgumentException){}
    if(old!=null)using(old){if(!old.WaitForExit(30000))throw new TimeoutException("Genesis ne s'est pas fermé.");}
    backup=target+".bak";File.Copy(target,backup,true);
    string staged=target+".new";File.Copy(source,staged,true);
    File.Replace(staged,target,null);replaced=true;
    Process.Start(new ProcessStartInfo(target){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(target)});
   }catch(Exception ex){
    if(replaced && backup!=null)try{File.Copy(backup,target,true);}catch{}
    MessageBox.Show("Mise à jour impossible : "+ex.Message,"Genesis",MessageBoxButtons.OK,MessageBoxIcon.Error);
   }
  }
 }
}