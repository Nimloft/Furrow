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
        bool cinemaFull;
        Task lights=Task.FromResult(false);
        string lightAddress,restoreLight;
        readonly JavaScriptSerializer cinemaJson=new JavaScriptSerializer();
        string RoutineFile {get{return Path.Combine(home,"cinema.txt");}}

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
            using(var form=new Form{Text="Furrow   /   Cinema Automation",StartPosition=FormStartPosition.CenterParent,
                FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Font=Font,
                ClientSize=new Size(480,274),BackColor=BackColor,ForeColor=ForeColor}){
                var content=DialogContent(form);
                var full=new ToggleSwitch(Palette){Left=28,Top=26,Width=400,Height=32,Checked=rows[0]=="True",Text="Go fullscreen during playback"};
                var lamp=new TextBox{Left=28,Top=108,Width=420,Text=rows[2],BackColor=RGB(Palette.Raised),
                    ForeColor=RGB(Palette.Text),BorderStyle=BorderStyle.FixedSingle,AccessibleName="WLED address"};
                var save=new ActionButton{Text="Save routine",Left=268,Width=180,Top=170,Height=48};
                StyleAction(save,true);
                save.Click+=delegate{
                    if(lamp.Text!=""&&!LocalLamp(lamp.Text)){DesktopPrompt(form,"Use a private IPv4 address or leave blank.");return;}
                    try{File.WriteAllLines(RoutineFile,new[]{full.Checked.ToString(),"Original",lamp.Text});form.Close();}
                    catch(IOException ex){DesktopPrompt(form,ex.Message);}
                };
                content.Controls.AddRange(new Control[]{full,lamp,save,
                    new Label{Text="Dim WLED · optional LAN address",Left=28,Top=76,Width=420}});
                form.ShowDialog(this);
            }
        }

        void BeginCinema()
        {
            var rows=Routine();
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
                    var state=cinemaJson.Deserialize<Dictionary<string,object>>(await client.GetStringAsync(address));
                    int brightness=Convert.ToInt32(state["bri"]);
                    if(!true.Equals(state["on"])||brightness<=25)return;
                    lightAddress=address;
                    restoreLight=cinemaJson.Serialize(new{on=true,bri=brightness});
                    await LampPost(client,address,"{\"bri\":25}");
                }
            }catch(Exception){
                Log("WLED unavailable.");
            }
        }
        static async Task LampPost(HttpClient client,string address,string body)
        {
            using(var content=new StringContent(body,System.Text.Encoding.UTF8,"application/json"))
            using(var result=await client.PostAsync(address,content))result.EnsureSuccessStatusCode();
        }
    }
}
