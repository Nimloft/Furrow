using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Security;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow
    {
#if RELEASE
        const string AppName="Furrow";
        const string ProfileName="Furrow\\Standalone";
#else
        const string AppName="Furrow Dev";
        const string ProfileName="Furrow-Silo-Dev";
#endif
        static readonly Version BuildVersion=typeof(Furrow).Assembly.GetName().Version;
        const string LatestUrl="https://api.github.com/repos/Nimloft/Furrow/releases/latest";
        const string AssetRoot="https://github.com/Nimloft/Furrow/releases/download/v";
        const string VersionPattern=@"\A(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)\z";
        sealed class ReleaseInfo {
            public string tag_name {get;set;}
            public bool draft {get;set;}
            public bool prerelease {get;set;}
        }
        static string Installer(string version){return "Furrow-"+version+"-Setup.exe";}
        static string VerifiedDigest(string version,byte[] manifest,string signature){
            if(!Regex.IsMatch(version,VersionPattern))throw new InvalidDataException("Invalid release version.");
            var pem=Resource("UpdateKey",false).Replace("-----BEGIN PUBLIC KEY-----","").Replace("-----END PUBLIC KEY-----","");
            var key=(Ed25519PublicKeyParameters)PublicKeyFactory.CreateKey(Convert.FromBase64String(pem));
            var verifier=new Ed25519Signer();
            verifier.Init(false,key);
            verifier.BlockUpdate(manifest,0,manifest.Length);
            if(!verifier.VerifySignature(Convert.FromBase64String(signature)))
                throw new InvalidDataException("Invalid release signature.");
            var entries=Regex.Matches(Encoding.ASCII.GetString(manifest),"^([0-9a-f]{64})  "+Regex.Escape(Installer(version))+"\\r?$",RegexOptions.Multiline);
            if(entries.Count!=1)throw new InvalidDataException("Missing or duplicate signed checksum.");
            return entries[0].Groups[1].Value;
        }
        static void VerifyInstaller(Stream source,string expected){
            using(var sha=SHA256.Create()){
                var hash=BitConverter.ToString(sha.ComputeHash(source)).Replace("-","");
                if(!hash.Equals(expected,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Installer checksum mismatch.");
            }
        }
        static bool Newer(string version){
            return version!=null && Regex.IsMatch(version,VersionPattern) && new Version(version+".0")>BuildVersion;
        }
        bool checking;
        DateTime lastUpdateCheck;
        // Compare the clock instead of using one long timer, which stops while the PC sleeps.
        static bool UpdateDue(DateTime last,DateTime now){return now-last>=TimeSpan.FromDays(1) || now<last;}
        void InstallUpdateChecks(){
            var timer=new Timer{Interval=30*60000};
            timer.Tick+=delegate{if(!checking && UpdateDue(lastUpdateCheck,DateTime.UtcNow))CheckUpdates(false);};
            FormClosed+=delegate{timer.Dispose();};
            timer.Start();
        }
        string updateStatus="Checks on startup and once a day, and downloads verified updates automatically. You choose when to restart.";
        event Action UpdateChanged;
        void SetUpdateStatus(string text){
            updateStatus=text;
            if(UpdateChanged!=null)UpdateChanged();
        }

        static string ReleaseHighlights(){
            var lines=Resource("ReleaseNotes",false).Split('\n');
            return string.Join("\r\n\r\n",lines.SkipWhile(line=>line.Trim()!="### What's new")
                .Skip(1).TakeWhile(line=>!line.StartsWith("#")).Where(line=>line.StartsWith("- "))
                .Select(line=>"•  "+line.Substring(2).Trim()));
        }

        LinkLabel AboutLine(string version){
            const string publisher="Nimloft",donate="Donate";
            var prefix=AppName+" "+version+"   ·   Windows x64   ·   Published by ";
            var text=prefix+publisher+"   ·   "+donate;
            var link=new LinkLabel{Text=text,Left=26,Top=52,AutoSize=true,TabStop=true,
                LinkColor=RGB(Palette.AccentText),ActiveLinkColor=RGB(Palette.Text)};
            link.Links.Clear();
            link.Links.Add(prefix.Length,publisher.Length,"https://nimloft.com/");
            link.Links.Add(text.Length-donate.Length,donate.Length,"https://ko-fi.com/nimloft");
            link.LinkClicked+=(sender,e)=>{
                var url=(string)e.Link.LinkData;
                try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
                catch(System.ComponentModel.Win32Exception){DesktopPrompt(link.FindForm(),"Open this address in your browser:\r\n"+url,AppName);}
            };
            return link;
        }

        void ShowFurrowSettings(){OpenSettings("About");}
        void OpenSettings(string page){
            if(mini)ExitMini();
            string version=BuildVersion.ToString(3);
            using(var heading=new Font("Segoe UI",13,FontStyle.Bold))
            using(var dialog=new Form{Text="Furrow settings",Icon=Icon,StartPosition=FormStartPosition.CenterParent,
                ClientSize=new Size(754,574),Font=Font,BackColor=RGB(Palette.Panel),ForeColor=RGB(Palette.Text),
                FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false}){
                var host=DialogContent(dialog);
                var content=new Panel{Name="About",Bounds=new Rectangle(174,0,580,540)};
                host.Controls.Add(content);
                var status=new Label{Left=26,Top=122,Width=524,Height=52,ForeColor=RGB(Palette.Muted)};
                var action=ShelfButton("Check for updates",delegate{
                    if(pendingVersion!=null){dialog.Close();InstallUpdate();}
                    else CheckUpdates(false);
                },true);
                action.Location=new Point(26,178);
                var close=ShelfButton("Close",dialog.Close);
                close.AutoSize=false;
                close.Bounds=new Rectangle(412,478,140,38);
                var notes=new TextBox{Text=ReleaseHighlights(),ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,TabStop=false,
                    BorderStyle=BorderStyle.None,BackColor=dialog.BackColor,ForeColor=dialog.ForeColor,
                    AccessibleName="Release notes",Left=28,Top=278,Width=524,Height=182};
                ThemeScroll(notes);
                content.Controls.AddRange(new Control[]{
                    new Label{Text="About",Font=heading,Left=26,Top=20,AutoSize=true},
                    AboutLine(version),
                    new Label{Text="Updater",Font=heading,Left=26,Top=86,AutoSize=true},
                    status,action,
                    new Label{Text="What’s new in "+version,Font=heading,Left=26,Top=236,AutoSize=true},
                    notes,close
                });
                Action refresh=delegate{
                    status.Text=updateStatus;
                    action.Visible=!checking;
                    action.Text=pendingVersion==null?"Check for updates":"Install "+pendingVersion+" and restart";
#if !RELEASE
                    if(!checking && !checkedRelease)status.Text="Development build. Check the latest release manually. Automatic downloads and installation are disabled.";
#endif
                };
                refresh();
                BuildPages(dialog,host,content,page);
                if(page=="About")dialog.ActiveControl=checking?close:action;
                UpdateChanged+=refresh;
                try{dialog.ShowDialog(this);}
                finally{UpdateChanged-=refresh;}
            }
        }
        string pendingVersion,updateFile,updateDigest;

#if !RELEASE
        bool checkedRelease;
#endif
        Button updateButton;
        readonly Timer updateNotice=new Timer{Interval=1000};

        async Task<string> FetchUpdate(HttpClient client,string version,string hash){
            var folder=Path.Combine(home,"Updates");
            Directory.CreateDirectory(folder);
            var path=Path.Combine(folder,Installer(version));
            if(File.Exists(path)){
                try{using(var old=File.OpenRead(path))VerifyInstaller(old,hash);return path;}
                catch(InvalidDataException){File.Delete(path);}
            }
            var tmp=path+"."+Guid.NewGuid().ToString("N")+".part";
            try{
                using(var response=await client.GetAsync(AssetRoot+version+"/"+Installer(version),HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false)){
                    response.EnsureSuccessStatusCode();
                    using(var input=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true)){
                        var buffer=new byte[81920];
                        int count;
                        while((count=await input.ReadAsync(buffer,0,buffer.Length).ConfigureAwait(false))>0){
                            if(output.Length+count>512L*1024*1024)throw new InvalidDataException("Oversized installer.");
                            await output.WriteAsync(buffer,0,count).ConfigureAwait(false);
                        }
                    }
                }
                using(var saved=File.OpenRead(tmp))VerifyInstaller(saved,hash);
                File.Move(tmp,path);
                return path;
            }finally{File.Delete(tmp);}
        }

        async void CheckUpdates(bool manual){
            if(checking){if(manual)DesktopPrompt(this,"An update check or download is in progress.",AppName);return;}
            checking=true;
#if !RELEASE
            checkedRelease=true;
#endif
            SetUpdateStatus("Checking for updates…");
            try{
                System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
                using(var client=new HttpClient{Timeout=TimeSpan.FromMinutes(5),MaxResponseContentBufferSize=1024*1024}){
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("Furrow/"+BuildVersion.ToString(3));
                    var release=json.Deserialize<ReleaseInfo>(await client.GetStringAsync(LatestUrl));
                    if(release==null || release.draft || release.prerelease || string.IsNullOrEmpty(release.tag_name) || !release.tag_name.StartsWith("v"))
                        throw new InvalidDataException("Invalid GitHub release.");
                    var version=release.tag_name.Substring(1);
                    if(!Regex.IsMatch(version,VersionPattern))throw new InvalidDataException("Invalid version.");
                    lastUpdateCheck=DateTime.UtcNow;
                    if(!allowInstall){
                        SetUpdateStatus("Latest release: "+version+". "+(Newer(version)?"A newer release is available.":"No newer release is available.")+" Development builds do not install updates.");
                        return;
                    }
                    if(!Newer(version)){
                        SetUpdateStatus("Furrow "+BuildVersion.ToString(3)+" is up to date. Updates are checked on startup and once a day.");
                        if(manual && !IsDisposed)DesktopPrompt(this,"Furrow "+BuildVersion.ToString(3)+" is up to date.",AppName);
                        return;
                    }
                    var root=AssetRoot+version+"/";
                    SetUpdateStatus("Downloading and verifying Furrow "+version+"…");
                    var manifest=await client.GetByteArrayAsync(root+"SHA256SUMS");
                    var hash=VerifiedDigest(version,manifest,await client.GetStringAsync(root+"SHA256SUMS.sig"));
                    var path=await Task.Run(()=>FetchUpdate(client,version,hash));
                    if(IsDisposed)return;
                    bool known=pendingVersion==version;
                    updateFile=path;updateDigest=hash;pendingVersion=version;
                    SetUpdateStatus("Furrow "+version+" is verified and ready to install.");
                    // Announce each version once. About keeps the install button.
                    if(known)return;
                    Alert("Furrow "+version+" is ready to install.");
                    if(updateButton==null){
                        updateButton=ShelfButton("",InstallUpdate,true);
                        updateButton.Anchor=AnchorStyles.Right|AnchorStyles.Top;
                        Controls.Add(updateButton);
                        int seconds=0;
                        updateNotice.Tick+=delegate{
                            bool show=localView==null && watchPage==null && !splash.Visible && pendingVersion!=null;
                            updateButton.Visible=show;
                            if(show){
                                updateButton.BringToFront();
                                if(++seconds>=30){updateNotice.Stop();updateButton.Hide();seconds=0;}
                            }
                        };
                        FormClosed+=delegate{updateNotice.Dispose();};
                    }
                    updateButton.Text="Install "+version+" and restart";
                    updateButton.Location=new System.Drawing.Point(ClientSize.Width-updateButton.PreferredSize.Width-24,18);
                    updateNotice.Start();
                }
            }catch(Exception ex){
                Log("Update check failed: "+ex.Message);
                SetUpdateStatus(pendingVersion==null?"Could not check, download or verify the update. Please try again.":
                    "Furrow "+pendingVersion+" is verified and ready to install.");
                if(manual && !IsDisposed)DesktopPrompt(this,"Could not verify or download the update.\n"+ex.Message,AppName);
            }finally{checking=false;if(UpdateChanged!=null)UpdateChanged();}
        }

#if RELEASE
        static readonly bool allowInstall=true;
#else
        static readonly bool allowInstall=false;
#endif
        void InstallUpdate(){
            if(working || localView!=null || watchPage!=null){
                DesktopPrompt(this,"Finish playback and pause any downloads first, then install from F2 → About.",AppName);return;
            }
            try{
                // Hold the verified file read-only through process creation.
                using(var file=new FileStream(updateFile,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    VerifyInstaller(file,updateDigest);
                    using(var setupProcess=Process.Start(new ProcessStartInfo(updateFile,"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /RELAUNCH"){
                        WorkingDirectory=Path.GetDirectoryName(updateFile),UseShellExecute=false
                    })){
                        if(setupProcess==null)throw new IOException("Installer could not start.");
                    }
                }
                Close();
            }catch(Exception ex){
                pendingVersion=null;
                SetUpdateStatus("Installation stopped. Check for updates again.");
                updateButton.Hide();
                DesktopPrompt(this,"Update stopped. Check for updates again.\n"+ex.Message,AppName);
            }
        }
    }
}
