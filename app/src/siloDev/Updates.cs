using System;
using System.Diagnostics;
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
        const string LatestUrl="https://api.github.com/repos/minimalhandle/Furrow/releases/latest";
        const string AssetRoot="https://github.com/minimalhandle/Furrow/releases/download/v";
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
        string pendingVersion,updateFile,updateDigest;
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
            if(checking){if(manual)MessageBox.Show(this,"An update check or download is in progress.",AppName);return;}
            checking=true;
            try{
                System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
                using(var client=new HttpClient{Timeout=TimeSpan.FromMinutes(5),MaxResponseContentBufferSize=1024*1024}){
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("Furrow/"+BuildVersion.ToString(3));
                    var release=json.Deserialize<ReleaseInfo>(await client.GetStringAsync(LatestUrl));
                    if(release==null || release.draft || release.prerelease || string.IsNullOrEmpty(release.tag_name) || !release.tag_name.StartsWith("v"))
                        throw new InvalidDataException("Invalid GitHub release.");
                    var version=release.tag_name.Substring(1);
                    if(!Regex.IsMatch(version,VersionPattern))throw new InvalidDataException("Invalid version.");
                    if(!Newer(version)){
                        if(manual && !IsDisposed)MessageBox.Show(this,"Furrow "+BuildVersion.ToString(3)+" is up to date.",AppName);
                        return;
                    }
                    var root=AssetRoot+version+"/";
                    var manifest=await client.GetByteArrayAsync(root+"SHA256SUMS");
                    var hash=VerifiedDigest(version,manifest,await client.GetStringAsync(root+"SHA256SUMS.sig"));
                    var path=await Task.Run(()=>FetchUpdate(client,version,hash));
                    if(IsDisposed)return;
                    updateFile=path;updateDigest=hash;pendingVersion=version;
                    if(updateButton==null){
                        updateButton=ShelfButton("",InstallUpdate,true);
                        updateButton.Anchor=AnchorStyles.Right|AnchorStyles.Top;
                        Controls.Add(updateButton);
                        int seconds=0;
                        updateNotice.Tick+=delegate{
                            bool show=surface==null && watchPage==null && !splash.Visible && pendingVersion!=null;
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
                if(manual && !IsDisposed)MessageBox.Show(this,"Could not verify or download the update.\n"+ex.Message,AppName);
            }finally{checking=false;}
        }

        void InstallUpdate(){
            if(working || surface!=null || watchPage!=null){
                MessageBox.Show(this,"Finish playback and pause any downloads first, then install from F2.",AppName);return;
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
                updateButton.Hide();
                MessageBox.Show(this,"Update stopped. Check for updates again.\n"+ex.Message,AppName);
            }
        }
    }
}
