using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow
    {
        Label studioStatus;
        bool studioBusy, cinemaFull;
        DateTime studioUntil;
        Task lights=Task.FromResult(false);
        string lightAddress,restoreLight;
        readonly JavaScriptSerializer studioJson=new JavaScriptSerializer();
        string RoutineFile {get{return Path.Combine(home,"cinema.txt");}}

        void StudioStatus(string text,int seconds)
        {
            if(surface==null)return;
            if(studioStatus==null){
                studioStatus=new Label{AutoSize=true,Left=24,Top=24,Padding=new Padding(16),
                    BackColor=BackColor,ForeColor=ForeColor,Font=Font};
                surface.Controls.Add(studioStatus);
            }
            studioStatus.MaximumSize=new Size(Math.Max(260,ClientSize.Width-48),Math.Max(120,ClientSize.Height-64));
            studioStatus.Text=text;
            studioStatus.Visible=!String.IsNullOrEmpty(text);
            studioStatus.BringToFront();
            studioUntil=DateTime.UtcNow.AddSeconds(seconds);
        }

        async void StudioAction(bool bookmark)
        {
            var active=surface;
            if(active==null || localMovie!=null)return;
            string file=null;
            try{
                if(!bookmark){
                    var raw=await web.ExecuteScriptAsync("window.frStudio?.credits()");
                    if(active==surface)StudioStatus(studioJson.Deserialize<string>(raw),10);
                    return;
                }
                var when=Seconds(position+offset);
                string image="";
                try{
                    file=Path.Combine(home,Guid.NewGuid().ToString("N")+".jpg");
                    Command("screenshot-to-file",file,"video");
                    if(File.Exists(file))using(var source=Image.FromFile(file))
                    using(var thumb=new Bitmap(source,160,90))
                    using(var stream=new MemoryStream()){
                        thumb.Save(stream,System.Drawing.Imaging.ImageFormat.Jpeg);
                        image="data:image/jpeg;base64,"+Convert.ToBase64String(stream.ToArray());
                    }
                }catch(Exception x){ Log("Studio frame capture failed, keeping timestamp: "+x.Message); }
                var result=await web.ExecuteScriptAsync("window.frStudio?.mark("+when+",'"+image+"')");
                if(active==surface)StudioStatus(result=="true"?"Saved to My Moments":"Select a Silo profile first",3);
            }catch(InvalidOperationException){}
            finally{if(file!=null)try{File.Delete(file);}catch(IOException){}}
        }

        async Task<bool> StudioTick(bool ended)
        {
            if(studioBusy || surface==null || watchPage==null || localMovie!=null)return false;
            var active=surface;
            studioBusy=true;
            try{
                bool paused=Number("pause")==1;
                var quote=Property("sub-text");
                var raw=await web.ExecuteScriptAsync("window.frStudio?.tick("+Seconds(position+offset)+","+
                    Seconds(Number("duration")+offset)+","+(paused?"true":"false")+","+(ended?"true":"false")+","+
                    studioJson.Serialize(quote=="—"?"":quote)+")");
                if(active!=surface)return true;
                var a=studioJson.Deserialize<Dictionary<string,object>>(raw);
                if(a==null)return false;
                if(a.ContainsKey("stop"))return true;
                if(a.ContainsKey("seek")){
                    double target=Convert.ToDouble(a["seek"])-offset;
                    if(target>=0 && target<Number("duration")){
                        Command("seek",Seconds(target),"absolute+exact");
                        Command("set","pause","no");
                        return true;
                    }
                }
                if(a.ContainsKey("resume")&&paused)Command("set","pause","no");
                if(DateTime.UtcNow>=studioUntil){
                    if(a.ContainsKey("status"))StudioStatus(Convert.ToString(a["status"])+"     B  Save moment     F9  Credits",0);
                    else if(studioStatus!=null)studioStatus.Visible=false;
                }
            }catch(Exception x){ Log("Studio navigation step failed: "+x.Message); /* Keep playback available. */ }
            finally{studioBusy=false;}
            return false;
        }

        static bool LocalLamp(string host)
        {
            IPAddress ip;
            if(!IPAddress.TryParse(host,out ip)||ip.ToString()!=host)return false;
            var b=ip.GetAddressBytes();
            return b.Length==4&&(b[0]==10||b[0]==192&&b[1]==168||b[0]==172&&b[1]>=16&&b[1]<=31);
        }

        string[] Routine()
        {
            try{
                if(File.Exists(RoutineFile)){
                    var rows=File.ReadAllLines(RoutineFile);
                    if(rows.Length==3)return rows;
                }
            }catch(IOException){}
            return new[]{"False","Original",""};
        }
        void RoutineSettings()
        {
            var rows=Routine();
            var theme=themes[themeIndex];
            using(var form=new Form{Text="Furrow   /   Cinema Automation",StartPosition=FormStartPosition.CenterParent,
                FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Font=Font,
                ClientSize=new Size(480,330),BackColor=BackColor,ForeColor=ForeColor}){
                var full=new CheckBox{Left=28,Top=26,Width=400,Height=32,Checked=rows[0]=="True",Text="Go fullscreen during native playback"};
                var audio=new ComboBox{Left=28,Top=100,Width=420,DropDownStyle=ComboBoxStyle.DropDownList};
                audio.Items.AddRange(new[]{"Original","Night · 40% volume","Dialogue · stereo"});
                audio.SelectedIndex=Math.Max(0,audio.Items.IndexOf(rows[1]));
                var lamp=new TextBox{Left=28,Top=184,Width=420,Text=rows[2]};
                var save=new Button{Text="Save routine",Left=268,Width=180,Top=250,Height=48,
                    FlatStyle=FlatStyle.Flat,BackColor=RGB(theme.Primary),ForeColor=RGB(theme.Ink)};
                save.Click+=delegate{
                    if(lamp.Text!=""&&!LocalLamp(lamp.Text)){MessageBox.Show(form,"Use a private IPv4 address or leave blank.");return;}
                    try{File.WriteAllLines(RoutineFile,new[]{full.Checked.ToString(),audio.Text,lamp.Text});form.Close();}
                    catch(IOException ex){MessageBox.Show(form,ex.Message);}
                };
                form.Controls.AddRange(new Control[]{full,audio,lamp,save,
                    new Label{Text="Audio profile",Left=28,Top=70,Width=410},
                    new Label{Text="Dim WLED · optional LAN address",Left=28,Top=152,Width=420}});
                form.ShowDialog(this);
            }
        }

        void BeginCinema()
        {
            var rows=Routine();
            if(rows[1].StartsWith("Night"))Option("volume","40");
            if(rows[1].StartsWith("Dialogue"))Option("audio-channels","stereo");
            cinemaFull=rows[0]=="True"&&!fullscreen&&FormBorderStyle!=FormBorderStyle.None;
            if(cinemaFull)SetFullscreen(true);
            if(LocalLamp(rows[2]))lights=Lighting(lights,"http://"+rows[2]+"/json/state");
        }
        void EndCinema()
        {
            if(cinemaFull&&!fullscreen)SetFullscreen(false);
            cinemaFull=false;
            lights=Lighting(lights,null);
        }
        // Serialise changes so a quick episode transition never snapshots dimmed lights.
        async Task Lighting(Task prior,string address)
        {
            await prior;
            try{
                using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false}){
                    Timeout=TimeSpan.FromSeconds(2),MaxResponseContentBufferSize=262144}){
                    if(restoreLight!=null){
                        await LampPost(client,lightAddress,restoreLight);
                        restoreLight=null;
                    }
                    if(address==null)return;
                    var state=studioJson.Deserialize<Dictionary<string,object>>(await client.GetStringAsync(address));
                    int brightness=Convert.ToInt32(state["bri"]);
                    if(!true.Equals(state["on"])||brightness<=25)return;
                    lightAddress=address;
                    restoreLight=studioJson.Serialize(new{on=true,bri=brightness});
                    await LampPost(client,address,"{\"bri\":25}");
                }
            }catch(Exception){
                if(!IsDisposed&&surface!=null)StudioStatus("WLED unavailable. Check the device.",4);
            }
        }
        static async Task LampPost(HttpClient client,string address,string body)
        {
            using(var content=new StringContent(body,System.Text.Encoding.UTF8,"application/json"))
            using(var result=await client.PostAsync(address,content))result.EnsureSuccessStatusCode();
        }
    }
}
