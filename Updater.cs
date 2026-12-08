using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.IO.Compression;
namespace Genesis {
 static class Updater {
  public static async Task Check(Form owner, Action<string> log) {
   ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
   using(var client=new HttpClient()) {
    client.DefaultRequestHeaders.UserAgent.ParseAdd("Ideo-Genesis/0.1");
    var response=await client.GetAsync("https://api.github.com/repos/lrcstephane-wq/genesis/releases/latest");
    if(response.StatusCode==HttpStatusCode.NotFound){log("Aucune release publiée.");return;}
    response.EnsureSuccessStatusCode();
    var release=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(await response.Content.ReadAsStringAsync());
    var tag=Convert.ToString(release["tag_name"]); Version latest;
    if(!Version.TryParse(tag.TrimStart('v'),out latest)) throw new InvalidOperationException("Version de release invalide : "+tag);
    var current=typeof(Updater).Assembly.GetName().Version;
    if(latest<=new Version(current.Major,current.Minor,current.Build)){log("Genesis est à jour.");return;}
    if(MessageBox.Show(owner,"Installer Genesis "+latest+" ?","Mise à jour",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    string url=null;
    foreach(var item in (System.Collections.ArrayList)release["assets"]) {
     var asset=(Dictionary<string,object>)item;
     if(Convert.ToString(asset["name"])=="Genesis.zip")url=Convert.ToString(asset["browser_download_url"]);
    }
    if(url==null || !url.StartsWith("https://github.com/lrcstephane-wq/genesis/releases/download/",StringComparison.Ordinal))throw new InvalidOperationException("Archive officielle introuvable.");
    var temp=Path.Combine(Path.GetTempPath(),"Genesis-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(temp);
    var zip=Path.Combine(temp,"Genesis.zip"); File.WriteAllBytes(zip,await client.GetByteArrayAsync(url));
    var stage=Path.Combine(temp,"stage"); ZipFile.ExtractToDirectory(zip,stage);
    var source=Path.Combine(stage,"Genesis.exe"); if(!File.Exists(source))throw new InvalidOperationException("Genesis.exe absent de l'archive.");
    var target=Application.ExecutablePath;
    var script=Path.Combine(temp,"update.ps1");
    File.WriteAllText(script,@"param([int]$OldPid,[string]$Source,[string]$Target)
$ErrorActionPreference='Stop'
try {
 Wait-Process -Id $OldPid -Timeout 30 -ErrorAction SilentlyContinue
 $backup=$Target+'.bak'
 Copy-Item -LiteralPath $Target -Destination $backup -Force
 try { Copy-Item -LiteralPath $Source -Destination $Target -Force; Start-Process -FilePath $Target }
 catch { Copy-Item -LiteralPath $backup -Destination $Target -Force; throw }
} catch { Add-Type -AssemblyName System.Windows.Forms; [System.Windows.Forms.MessageBox]::Show($_.Exception.Message,'Genesis update') }
");
    Process.Start(new ProcessStartInfo("powershell.exe",$"-NoProfile -File \"{script}\" -OldPid {Process.GetCurrentProcess().Id} -Source \"{source}\" -Target \"{target}\""){UseShellExecute=false,CreateNoWindow=true});
    Application.Exit();
   }
  }
 }
}