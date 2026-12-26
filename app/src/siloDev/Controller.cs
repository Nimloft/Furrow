using System;
using System.Drawing;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Windows.Gaming.Input;
using System.Linq;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow
    {
        readonly Timer padTimer=new Timer{Interval=50};
        string held;
        int repeats,cursorKey;
        TableLayoutPanel keyboard;
        bool upper,symbols;
        readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
        async void WebAction(string action,string value=null){
            var core=web.CoreWebView2;
            if(core==null || !WebAvailable || !SameOrigin(server,new Uri(core.Source)))return;
            try{
                var response=await core.ExecuteScriptAsync("window.frControl?.("+json.Serialize(action)+","+json.Serialize(value)+")");
                if(response=="\"downloads\"" && !IsDisposed && core==web.CoreWebView2)ShowDownloads();
                if(response=="\"keyboard\"" && !IsDisposed && core==web.CoreWebView2)OpenKeyboard();
            }catch(InvalidOperationException){}
        }
        void InstallDesktop(){
            TaskbarInit();
            InstallSmartDownloads();
            InstallProgressSync();
            InstallRoutes();
            padTimer.Tick+=delegate{
                if(!Enabled || ActiveForm!=this){held=null;padTimer.Interval=1000;return;}
                try{
                    string key=null;
                    var pads=Gamepad.Gamepads;
                    padTimer.Interval=pads.Count==0?1500:50;
                    foreach(var pad in pads){
                        key=PadKey(pad.GetCurrentReading());
                        if(key!=null)break;
                    }
                    if(key!=held){held=key;repeats=0;}
                    else if(key==null || ++repeats<8 || repeats%2!=0 ||
                        !(new[]{"left","right","up","down","louder","quieter","forward","rewind"}).Contains(key))return;
                    if(key!=null)PadAction(key);
                }catch(System.Runtime.InteropServices.COMException){held=null;}catch(PlatformNotSupportedException){padTimer.Stop();}
            };
            // Poll slowly until a controller appears, then at 50 ms.
            try{Gamepad.GamepadAdded+=(s,pad)=>{if(!IsDisposed && IsHandleCreated)BeginInvoke(new Action(()=>padTimer.Interval=50));};}
            catch(Exception e){Log("Gamepad events unavailable: "+e.Message);}
            padTimer.Start();
            FormClosed+=delegate{padTimer.Dispose();};
        }
        static string PadKey(GamepadReading r){
            var b=r.Buttons;
            if((b&GamepadButtons.LeftThumbstick)!=0)return "replay";
            if((b&GamepadButtons.RightThumbstick)!=0)return "surf";
            if((b&GamepadButtons.B)!=0)return "back";
            if((b&GamepadButtons.A)!=0)return "accept";
            if((b&GamepadButtons.X)!=0)return "toggle";
            if((b&GamepadButtons.Y)!=0)return "search";
            if((b&GamepadButtons.Menu)!=0)return "menu";
            if((b&GamepadButtons.View)!=0)return "view";
            if((b&GamepadButtons.LeftShoulder)!=0)return "rewind";
            if((b&GamepadButtons.RightShoulder)!=0)return "forward";
            if(r.LeftTrigger>.55)return "quieter";
            if(r.RightTrigger>.55)return "louder";
            if((b&GamepadButtons.DPadLeft)!=0 || r.LeftThumbstickX<-.55)return "left";
            if((b&GamepadButtons.DPadRight)!=0 || r.LeftThumbstickX>.55)return "right";
            if((b&GamepadButtons.DPadUp)!=0 || r.LeftThumbstickY>.55)return "up";
            if((b&GamepadButtons.DPadDown)!=0 || r.LeftThumbstickY<-.55)return "down";
            return null;
        }
        async void PanelPad(string key){
            try{
                var id=json.Deserialize<string>(await web.ExecuteScriptAsync("window.frPanelPad?.("+json.Serialize(key)+")??null"));
                Button b;
                if(id!=null && actions.TryGetValue(id,out b) && !b.IsDisposed && b.Visible && b.Enabled)b.PerformClick();
            }catch(InvalidOperationException){}
        }
        void PadAction(string key){
            if(keyboard!=null){KeyboardAction(key);return;}
            if(localView!=null){if(key=="back")CloseLocal();else PlayerAction(key=="search"?"subs":key);return;}
            if(stallOffer!=null && stallOffer.Visible && key=="view"){stallOffer.PerformClick();return;}
            if(surface!=null && Controls.GetChildIndex(web)<Controls.GetChildIndex(surface)){
                if(key=="back"){if(surface==downloadPanel)CloseDownloads();else CloseOmega();}
                else if(key=="accept"||key=="left"||key=="right"||key=="up"||key=="down")PanelPad(key);
                return;
            }
            if(downloadPanel!=null){
                if(key=="back")CloseDownloads();
                else if(key=="accept"){var b=ActiveControl as Button;if(b!=null)b.PerformClick();}
                else SelectNextControl(ActiveControl,key=="down"||key=="right",true,true,true);
                return;
            }
            if(setup.Visible){
                if(key=="accept"){var button=ActiveControl as Button;if(button!=null)button.PerformClick();else OpenKeyboard();}
                else if(key=="view")ShowDownloads();
                else if(key=="up"||key=="down")SelectNextControl(ActiveControl,key=="down",true,true,true);
                return;
            }
            bool playing=watchPage!=null;
            if(key=="replay" || key=="surf"){if(playing)PlayerAction(key);return;}
            if(key=="view"){ShowDownloads();return;}
            if(key=="menu"){if(playing)PlayerAction("toggle");else ShowDownloads();return;}
            if(key=="search" && playing){PlayerAction("subs");return;}
            if(playing && (key=="toggle"||key=="forward"||key=="rewind"||key=="louder"||key=="quieter"))PlayerAction(key);
            else WebAction(key);
        }
        void OpenKeyboard(){
            if(keyboard!=null)return;
            keyboard=new TableLayoutPanel{ColumnCount=10,RowCount=5,Dock=DockStyle.Bottom,
                BackColor=RGB(Palette.Panel),Padding=new Padding(12),Height=Math.Min(290,ClientSize.Height/2)};
            for(int i=0;i<10;i++)keyboard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,10));
            for(int i=0;i<5;i++)keyboard.RowStyles.Add(new RowStyle(SizeType.Percent,20));
            Controls.Add(keyboard);keyboard.BringToFront();cursorKey=10;upper=symbols=false;
            for(int i=0;i<50;i++){
                int n=i;
                var b=new DesktopButton{FlatStyle=FlatStyle.Flat,UseMnemonic=false,Dock=DockStyle.Fill,Margin=new Padding(2),TabStop=false};
                b.FlatAppearance.BorderSize=0;
                b.Click+=delegate{cursorKey=n;KeyboardAction("accept");};
                keyboard.Controls.Add(b,i%10,i/10);
            }
            PaintKeys();
            FitKeyboard();
        }
        void FitKeyboard(){
            if(keyboard==null || keyboard.IsDisposed)return;
            keyboard.Height=Math.Min(290,Math.Max(160,ClientSize.Height/2));
            if(setup.Visible)CenterSetup();
        }
        void CloseKeyboard(){
            if(keyboard==null)return;
            keyboard.Dispose();keyboard=null;
            if(setup.Visible)CenterSetup();
            if(setup.Visible)address.Focus();else web.Focus();
        }
        string KeyLabel(int n){
            if(n>=40)return new[]{"Shift",symbols?"ABC":"#+=","@","/","Space",":",".","⌫","Close","Done"}[n-40];
            var keys=symbols?"!@#$%^&*()_+-=[]{};:'\"\\|,.<>/?~€£¥•?!®©…":"1234567890qwertyuiopasdfghjkl-zxcvbnm,._";
            return (upper?keys.ToUpperInvariant():keys).Substring(n,1);
        }
        void PaintKeys(){
            for(int i=0;i<50;i++){
                var b=keyboard.Controls[i];b.Text=KeyLabel(i);
                b.BackColor=i==cursorKey?RGB(Palette.Primary):RGB(Palette.Raised);
                b.ForeColor=i==cursorKey?RGB(Palette.Ink):ForeColor;
            }
        }
        void KeyboardAction(string action){
            if(action=="back"){CloseKeyboard();return;}
            if(action=="left")cursorKey=(cursorKey+49)%50;
            if(action=="right")cursorKey=(cursorKey+1)%50;
            if(action=="up")cursorKey=(cursorKey+40)%50;
            if(action=="down")cursorKey=(cursorKey+10)%50;
            if(action=="accept" || action=="toggle" || action=="menu"){
                var value=action=="toggle"?"⌫":action=="menu"?"Done":KeyLabel(cursorKey);
                if(value=="Close"){CloseKeyboard();return;}
                if(value=="Shift")upper=!upper;
                else if(value=="ABC"||value=="#+=")symbols=!symbols;
                else{
                    if(value=="Space")value=" ";
                    if(value=="⌫")value="Backspace";
                    if(setup.Visible){
                        if(value=="Done"){CloseKeyboard();connect.PerformClick();return;}
                        if(value=="Backspace" && address.SelectionLength==0 && address.SelectionStart>0)address.Select(address.SelectionStart-1,1);
                        address.SelectedText=value=="Backspace"?"":value;
                    }else WebAction("type",value);
                    if(value=="Done"){CloseKeyboard();return;}
                }
            }
            PaintKeys();
        }
    }
}
