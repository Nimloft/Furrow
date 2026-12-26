using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Furrow.SiloDev
{
    // A small rotating log under the profile, crash handlers, Shift+F2 → Integration
    // health and Shift+F2 → Troubleshooting → Copy diagnostics. Signed URLs and tokens are redacted
    // before anything is written.
    internal sealed partial class Furrow
    {
        static string logFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),ProfileName,"Logs");
        static readonly object logLock=new object();
        const long LogLimit=1024*1024;
        string LogFile{get{return Path.Combine(logFolder,"furrow.log");}}

        internal static string Redact(string text){
            if(string.IsNullOrEmpty(text))return text;
            text=Regex.Replace(text,@"(https?://[^\s?#""']+)\?[^\s""']*","$1?…");
            text=Regex.Replace(text,@"(?i)\b(bearer|token|signature|sig|key)([=:\s]+)[A-Za-z0-9\-._~+/%]{8,}=*","$1$2…");
            return text;
        }

        // WebView2 (Crashpad) writes minidumps under the browser profile.
        internal static FileInfo[] CrashReports(string profile){
            try{
                var reports=new DirectoryInfo(Path.Combine(profile,"Browser","EBWebView","Crashpad","reports"));
                return reports.Exists?reports.GetFiles("*.dmp").OrderByDescending(f=>f.LastWriteTimeUtc).ToArray():new FileInfo[0];
            }catch(Exception){return new FileInfo[0];}
        }

        internal static void Log(string message){
#if SMOKE
            Console.WriteLine("LOG "+message);
#endif
            try{
                lock(logLock){
                    Directory.CreateDirectory(logFolder);
                    var path=Path.Combine(logFolder,"furrow.log");
                    var info=new FileInfo(path);
                    if(info.Exists && info.Length>LogLimit){
                        var old=Path.Combine(logFolder,"furrow.1.log");
                        File.Delete(old);File.Move(path,old);
                    }
                    File.AppendAllText(path,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+"  "+Redact(message).Replace("\r","").Replace("\n","\n    ")+Environment.NewLine);
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }

        // Call before the first window is created.
        internal static void InstallCrashHandlers(){
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException+=(s,e)=>{
                Log("Unhandled UI error: "+e.Exception);
                MessageBox.Show("Furrow hit an unexpected error and saved the details to its log.\n\n"+
                    "If it keeps happening, open Shift+F2 → Troubleshooting → Copy diagnostics and paste the result into an issue.\n\n"+Redact(e.Exception.Message),
                    AppName,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            };
            AppDomain.CurrentDomain.UnhandledException+=(s,e)=>Log("Fatal error"+(e.IsTerminating?" (closing)":"")+": "+e.ExceptionObject);
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException+=(s,e)=>{Log("Background task error: "+e.Exception);e.SetObserved();};
        }

        sealed class HookState{
            public string name{get;set;}
            public string feature{get;set;}
            public bool optional{get;set;}
            public bool applies{get;set;}
            public bool? found{get;set;}
            public double lastSeen{get;set;}
        }

        async System.Threading.Tasks.Task<List<HookState>> ReadHealth(){
            var core=web.CoreWebView2;
            if(core==null || server==null || !SameOrigin(server,new Uri(core.Source)))return null;
            var raw=await core.ExecuteScriptAsync("window.frHooks?JSON.stringify(window.frHooks.health()):null");
            var text=json.Deserialize<string>(raw);
            return text==null?null:json.Deserialize<List<HookState>>(text);
        }

        // Log each required hook the current page should provide but does not,
        // once per run, so Copy diagnostics shows a Silo change without F2.
        readonly HashSet<string> reportedHooks=new HashSet<string>();
        async void LogMissingHooks(){
            try{
                await System.Threading.Tasks.Task.Delay(8000);
                if(IsDisposed)return;
                var states=await ReadHealth();
                if(states==null)return;
                foreach(var h in states)
                    if(h.applies && h.found==false && !h.optional && reportedHooks.Add(h.name))
                        Log("Silo hook missing on this page: "+h.name+" ("+h.feature+")");
            }catch(Exception e){Log("Hook check failed: "+e.Message);}
        }

        static string Seen(double stamp){
            if(stamp<=0)return "Never on this profile";
            var when=DateTimeOffset.FromUnixTimeMilliseconds((long)stamp).LocalDateTime;
            var age=DateTime.Now-when;
            return age.TotalMinutes<2?"Just now":age.TotalHours<1?(int)age.TotalMinutes+" min ago":
                age.TotalDays<1?(int)age.TotalHours+" h ago":when.ToString("d MMM yyyy");
        }

        static string Status(HookState h){
            if(h.found==true)return "Found here";
            if(h.found==false)return h.optional?"Not on this page":"Missing here";
            return h.lastSeen>0?"Other pages":"Not seen yet";
        }

        async void ShowIntegrationHealth(){
            List<HookState> states;
            try{states=await ReadHealth();}
            catch(Exception e){Log("Integration health failed: "+e);states=null;}
            if(IsDisposed)return;
            if(states==null){
                DesktopPrompt(this,"Open a Silo page first. Integration health reads the page Furrow is showing.",AppName);
                return;
            }
            var missing=states.Where(h=>h.found==false && !h.optional).Select(h=>h.name).ToList();
            if(missing.Count>0)Log("Integration health: missing "+string.Join(", ",missing)+" on "+new Uri(web.CoreWebView2.Source).AbsolutePath);
            var dialog=new Form{Text="Furrow   |   Integration health",BackColor=BackColor,ForeColor=ForeColor,Font=Font,
                Width=Math.Min(1100,Width),Height=Math.Min(640,Height),StartPosition=FormStartPosition.CenterParent,
                MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false,KeyPreview=true};
            var content=DialogContent(dialog);
            var intro=new Label{Dock=DockStyle.Top,Height=64,Padding=new Padding(14,10,14,0),
                Text="Furrow relies on these parts of Silo's web client. \"Missing here\" on the page that should have it "+
                     "means a Silo update changed it and the feature may not work until Furrow is updated."};
            var list=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,HeaderStyle=ColumnHeaderStyle.Nonclickable,
                BackColor=BackColor,ForeColor=ForeColor,BorderStyle=BorderStyle.None};
            list.Columns.Add("Hook",170);list.Columns.Add("Used by",440);list.Columns.Add("This page",150);list.Columns.Add("Last seen",180);
            list.SizeChanged+=delegate{
                list.Columns[3].Width=Math.Max(180,list.ClientSize.Width-list.Columns[0].Width-list.Columns[1].Width-list.Columns[2].Width);
            };
            ThemeScroll(list);
            list.OwnerDraw=true;
            list.DrawColumnHeader+=(s,e)=>{
                using(var brush=new System.Drawing.SolidBrush(RGB(Palette.Raised)))e.Graphics.FillRectangle(brush,e.Bounds);
                TextRenderer.DrawText(e.Graphics,e.Header.Text,Font,e.Bounds,RGB(Palette.Muted),
                    TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
            };
            list.DrawItem+=(s,e)=>e.DrawDefault=true;
            list.DrawSubItem+=(s,e)=>e.DrawDefault=true;
            foreach(var h in states.OrderBy(h=>h.found==false&&!h.optional?0:1).ThenBy(h=>h.name)){
                var row=new ListViewItem(new[]{h.name,h.feature,Status(h),Seen(h.lastSeen)});
                if(h.found==false && !h.optional)row.ForeColor=Palette.Name=="Light"?System.Drawing.Color.Firebrick:System.Drawing.Color.FromArgb(255,150,130);
                list.Items.Add(row);
            }
            var close=ShelfButton("Close",dialog.Close);
            close.Dock=DockStyle.Bottom;
            content.Controls.AddRange(new Control[]{list,intro,close});
            using(dialog)dialog.ShowDialog(this);
        }

        async System.Threading.Tasks.Task<string> TestReport(){
            var text=new StringBuilder();
            text.AppendLine("Furrow "+BuildVersion.ToString(3)+(AppName=="Furrow"?"":" (dev build)"));
            text.AppendLine("Windows "+Environment.OSVersion.Version+(Environment.Is64BitOperatingSystem?" x64":""));
            try{text.AppendLine("WebView2 "+Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString());}
            catch(Exception){text.AppendLine("WebView2 unavailable");}
            text.AppendLine("Server: "+(server==null?"not set":server.Scheme+(Omega(server)?" · Omega":""))+" · saved servers "+(desktopPrefs.servers==null?0:desktopPrefs.servers.Count));
            text.AppendLine("Page: "+(web.CoreWebView2==null||server==null?"none":Regex.Replace(ItemlessPath(web.CoreWebView2.Source),@"/[^/]*\d[^/]*","/…")));
            text.AppendLine("Theme: "+(themed?Palette.Name:"Silo")+" · zoom "+zoom+"% · player "+"Silo Web"+
                (reduceMotion?" · reduce motion":""));
            text.AppendLine("Playback: "+(localView!=null?"offline":watchPage!=null?"web":"idle")+" · downloads "+(working?"running":"idle"));
            text.AppendLine();text.Append(RouteReport());
            text.Append(DownloadReport());
            var crashes=CrashReports(home);
            text.AppendLine("WebView2 crash reports: "+crashes.Length+(crashes.Length>0?" · latest "+crashes[0].LastWriteTime.ToString("yyyy-MM-dd HH:mm"):""));
            try{
                var states=await ReadHealth();
                if(states!=null){
                    text.AppendLine();text.AppendLine("Integration health");
                    foreach(var h in states)text.AppendLine("  "+h.name.PadRight(14)+Status(h).PadRight(18)+Seen(h.lastSeen));
                }
            }catch(Exception e){text.AppendLine("Integration health failed: "+e.Message);}
            text.AppendLine();text.AppendLine("Recent log");
            try{
                if(File.Exists(LogFile)){
                    string[] lines;
                    lock(logLock)lines=File.ReadAllLines(LogFile);
                    foreach(var line in lines.Skip(Math.Max(0,lines.Length-150)))text.AppendLine(line);
                }else text.AppendLine("  (empty)");
            }catch(IOException e){text.AppendLine("  Could not read log: "+e.Message);}
            return HideAddresses(Redact(text.ToString()),KnownHosts());
        }
        async void CopyDiagnostics(){
            var text=await TestReport();
            if(IsDisposed)return;
            try{
                Clipboard.SetText(text);
                DesktopPrompt(this,"Test report copied. Paste it into a message or a Furrow issue.\n\nIt includes versions, address speeds, download counts, integration health and the recent log, "+
                    "with server addresses, signed links and tokens removed. Review before posting.",AppName);
            }catch(System.Runtime.InteropServices.ExternalException){
                DesktopPrompt(this,"The clipboard is busy. Try again.",AppName);
            }
        }

        string ItemlessPath(string source){
            Uri page;
            return Uri.TryCreate(source,UriKind.Absolute,out page)?page.AbsolutePath:"";
        }

        void OpenLogFolder(){
            try{
                Directory.CreateDirectory(logFolder);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe","\""+logFolder+"\""){UseShellExecute=false});
            }catch(Exception e){DesktopPrompt(this,"Could not open the log folder.\n"+e.Message,AppName);}
        }
    }
}
