using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow
    {
        [System.Runtime.InteropServices.DllImport("uxtheme.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd,string app,string classes);
        void RefreshScroll(Control view){
            if(view.IsHandleCreated)SetWindowTheme(view.Handle,Palette.Name=="Light"?"Explorer":"DarkMode_Explorer",null);
        }
        void ThemeScroll(Control view){
            view.HandleCreated+=delegate{RefreshScroll(view);};
            RefreshScroll(view);
        }
        Panel DialogContent(Form dialog){
            dialog.FormBorderStyle=FormBorderStyle.None;
            dialog.ShowInTaskbar=false;
            dialog.BackColor=RGB(Palette.Panel);
            dialog.ForeColor=RGB(Palette.Text);
            dialog.KeyPreview=true;
            dialog.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;dialog.Close();}};
            var bar=new CanvasPanel{Dock=DockStyle.Top,Height=34,BackColor=caption.BackColor};
            bar.Paint+=(sender,e)=>{
                TurnMark(e.Graphics,new Rectangle(10,5,24,24),RGB(Palette.Primary));
                Ink(e.Graphics,dialog.Text,new Rectangle(40,0,bar.Width-92,34),"Segoe UI",13,dialog.ForeColor,true);
            };
            bar.MouseDown+=(sender,e)=>{
                if(e.Button!=MouseButtons.Left)return;
                ReleaseCapture();
                SendMessage(dialog.Handle,0xA1,new IntPtr(2),IntPtr.Zero);
            };
            var dismiss=new DesktopButton{Text="\uE8BB",AccessibleName="Close "+dialog.Text,Dock=DockStyle.Right,
                Width=46,Font=new Font("Segoe MDL2 Assets",10),FlatStyle=FlatStyle.Flat,TabStop=false};
            dismiss.FlatAppearance.BorderSize=0;
            dismiss.FlatAppearance.MouseOverBackColor=Color.Firebrick;
            dismiss.Click+=delegate{dialog.Close();};
            bar.Controls.Add(dismiss);
            var content=new Panel{Dock=DockStyle.Fill};
            dialog.Controls.Add(content);
            dialog.Controls.Add(bar);

            return content;
        }
        DialogResult DesktopPrompt(Form owner,string text,string title=AppName,bool question=false){
            int height=Math.Min(280,Math.Max(60,TextRenderer.MeasureText(text,Font,new Size(466,0),
                TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+20));
            using(var dialog=new Form{Text=title,Font=Font,ClientSize=new Size(520,height+124),
                StartPosition=FormStartPosition.CenterParent}){
                var content=DialogContent(dialog);
                var message=new TextBox{Multiline=true,ReadOnly=true,TabStop=false,BorderStyle=BorderStyle.None,
                    BackColor=dialog.BackColor,ForeColor=dialog.ForeColor,Text=text.Replace("\r\n","\n").Replace("\n","\r\n"),
                    Bounds=new Rectangle(24,16,472,height),ScrollBars=height==280?ScrollBars.Vertical:ScrollBars.None};
                ThemeScroll(message);
                var cancel=ShelfButton(question?"No":"OK",()=>dialog.DialogResult=question?DialogResult.No:DialogResult.OK,!question);
                cancel.AutoSize=false;
                cancel.Bounds=new Rectangle(372,height+28,124,40);
                content.Controls.AddRange(new Control[]{message,cancel});
                if(question){
                    var yes=ShelfButton("Yes",()=>dialog.DialogResult=DialogResult.Yes,true);
                    yes.AutoSize=false;
                    yes.Bounds=new Rectangle(236,height+28,124,40);
                    content.Controls.Add(yes);
                }
                dialog.ActiveControl=cancel;
                return dialog.ShowDialog(owner);
            }
        }
        sealed class CanvasPanel:Panel {
            public CanvasPanel(){DoubleBuffered=true;ResizeRedraw=true;}
        }

        sealed class BufferedFlow:FlowLayoutPanel {
            public BufferedFlow(){DoubleBuffered=true;}
        }

        static GraphicsPath Shape(Rectangle r,int radius){
            var path=new GraphicsPath();
            int d=Math.Min(radius*2,Math.Min(r.Width,r.Height));
            if(d<2)path.AddRectangle(r);
            else{
                path.AddArc(r.X,r.Y,d,d,180,90);
                path.AddArc(r.Right-d,r.Y,d,d,270,90);
                path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
                path.AddArc(r.X,r.Bottom-d,d,d,90,90);
                path.CloseFigure();
            }
            return path;
        }
        int Corner {get{return 6;}}
        string DisplayFace {get{return "Segoe UI";}}
        // WinForms flat buttons also draw a default-button border when focused.
        // Keep keyboard focus visible independently of pointer activation.
        class DesktopButton:Button {
            bool pointer;
            public override void NotifyDefault(bool value){base.NotifyDefault(false);}
            protected override bool ShowFocusCues {get{return !pointer && base.ShowFocusCues;}}
            protected override void OnMouseDown(MouseEventArgs e){
                pointer=true;
                base.OnMouseDown(e);
                Invalidate();
            }
            protected override void OnKeyDown(KeyEventArgs e){
                pointer=false;
                Invalidate();
                base.OnKeyDown(e);
            }
            protected override void OnLostFocus(EventArgs e){
                pointer=false;
                base.OnLostFocus(e);
            }
        }
        sealed class ActionButton:DesktopButton {
            int radius;
            public int Radius {
                get{return radius;}
                set{if(radius!=value){radius=value;ClipCorners();}}
            }
            protected override void OnSizeChanged(EventArgs e){
                base.OnSizeChanged(e);
                ClipCorners();
            }
            void ClipCorners(){
                if(radius==0 || Width<6 || Height<6){Region=null;return;}
                using(var path=Shape(Rectangle.Inflate(ClientRectangle,-1,-1),radius))
                    Region=new Region(path);
            }
            public Color FocusRing;
            public string NavigationIcon;
            string Symbol {
                get {
                    if(NavigationIcon!=null)return NavigationIcon;
                    if(Text=="Pause download")return "\uE769";
                    if(Text=="Cancel download"||Text=="Cancel"||Text=="Close")return "\uE711";
                    if(Text=="Run again")return "\uE72C";
                    if(Text=="Use recommendation"||Text.Contains(".ompremium.cc"))return "\uE774";
                    if(Text=="Connect")return "\uE72A";
                    if(Text=="Play"||Text=="Resume")return "\uE768";
                    if(Text=="Downloads"||Text.StartsWith("Download "))return "\uE896";
                    if(Text=="Smart Downloads")return "\uE713";
                    if(Text=="Saved titles"||Text=="Keep")return "\uE74E";
                    if(Text=="Remove")return "\uE74D";
                    if(Text=="Refresh now")return "\uE72C";
                    return "";
                }
            }
            public override Size GetPreferredSize(Size proposed){
                var size=base.GetPreferredSize(proposed);
                if(!string.IsNullOrEmpty(Text)&&Symbol!="")size.Width+=21;
                size.Height=Math.Max(38,size.Height);
                return size;
            }
            bool hot;
            public ActionButton(){
                DoubleBuffered=true;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
                Cursor=Cursors.Hand;UseMnemonic=false;UseVisualStyleBackColor=false;
            }
            protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
            protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=false;Invalidate();}
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.Clear(Parent.BackColor);
                var box=Rectangle.Inflate(ClientRectangle,-2,-2);
                using(var shape=Shape(box,Radius))
                using(var fill=new SolidBrush(hot?ControlPaint.Light(BackColor,.15f):BackColor))
                using(var edge=new Pen(FocusRing,2)){
                    g.FillPath(fill,shape);
                    if(Focused && ShowFocusCues)g.DrawPath(edge,shape);
                }
                string glyph=Symbol;
                if(glyph!=""&&box.Width>48){
                    int width=TextRenderer.MeasureText(g,Text,Font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width;
                    int left=box.Left+(NavigationIcon!=null?12:Math.Max(3,(box.Width-width-21)/2));
                    using(var face=new Font("Segoe MDL2 Assets",14,FontStyle.Regular,GraphicsUnit.Pixel))
                        TextRenderer.DrawText(g,glyph,face,new Rectangle(left,box.Top,17,box.Height),ForeColor,
                            TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter);
                    box.X+=21;box.Width-=21;
                }
                var align=TextFormatFlags.HorizontalCenter;
                if(TextAlign==ContentAlignment.MiddleLeft && (glyph=="" || NavigationIcon!=null)){
                    box.X+=14;box.Width-=20;align=TextFormatFlags.Left;
                }
                TextRenderer.DrawText(g,Text,Font,box,Enabled?ForeColor:Color.Gray,
                    TextFormatFlags.VerticalCenter|align|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
            }
        }
        void StyleAction(Button b,bool primary){
            var a=b as ActionButton;
            if(a!=null){a.Radius=Corner;a.FocusRing=RGB(Palette.Text);}
            b.BackColor=RGB(primary?Palette.Primary:Palette.Raised);
            b.ForeColor=RGB(primary?Palette.Ink:Palette.Text);
            b.Invalidate();
        }
        static void Ink(Graphics g,string value,Rectangle box,string family,int pixels,Color color,bool bold=false){
            using(var f=new Font(family,pixels,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
                TextRenderer.DrawText(g,value,f,box,color,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter);
        }

        void Landscape(Graphics g,Rectangle bounds){
            if(bounds.Width<2||bounds.Height<2)return;
            using(var bg=new LinearGradientBrush(bounds,RGB(Palette.Base),RGB(Palette.Panel),15f))
                g.FillRectangle(bg,bounds);
            if(bounds.Width<850)return;
            var saved=g.Save();
            g.SetClip(bounds,CombineMode.Intersect);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(bounds.Right,bounds.Bottom);
            using(var line=new Pen(Color.FromArgb(35,RGB(Palette.Primary)),1)){
                for(int i=0;i<16;i++){
                    float r=bounds.Width*(.14f+i*.017f);
                    g.DrawArc(line,-r,-r*.72f,2*r,1.44f*r,180,90);
                }
            }
            g.Restore(saved);
        }

        Rectangle entryBox;
        void BuildSetup(){
            setup.Dock=DockStyle.Fill;
            address.BorderStyle=BorderStyle.None;
            address.Font=new Font("Segoe UI",11);
            connect.Font=new Font("Segoe UI",10,FontStyle.Bold);
            address.AccessibleName="Silo server address";
            address.GotFocus+=delegate{setup.Invalidate(Rectangle.Inflate(entryBox,2,2));};
            address.LostFocus+=delegate{setup.Invalidate(Rectangle.Inflate(entryBox,2,2));};
            status.UseMnemonic=false;status.AutoEllipsis=true;
            status.BackColor=Color.Transparent;
            connect.Text="Connect";
            downloads=ShelfButton("Downloads",ShowDownloads);
            downloads.AutoSize=false;
            setup.Controls.AddRange(new Control[]{address,status,connect,downloads});
            setup.Paint+=PaintSetup;
            setup.Resize+=delegate{CenterSetup();};
        }
        int SetupSpace {
            get{return keyboard==null?setup.Height:Math.Min(setup.Height,ClientSize.Height-keyboard.Height-setup.Top);}
        }
        void CenterSetup(){
            int w=setup.Width,h=SetupSpace;
            if(w<400||h<120)return;
            int x=Math.Max(26,w/11),width=Math.Min(w-2*x,Math.Min(490,Math.Max(370,w*36/100)));
            int top=h<300?36:h<510?Math.Min(h/2-14,h-160):h/2;
            int height=h<190?34:42;
            entryBox=new Rectangle(x,top,width,height);
            address.SetBounds(x+17,top+(height-address.PreferredHeight)/2,width-34,address.PreferredHeight);
            status.SetBounds(x,entryBox.Bottom+5,width,Math.Min(54,Math.Max(20,h-entryBox.Bottom-height-16)));
            int line=status.Bottom+6;
            connect.SetBounds(x,line,downloads.Visible?width/2-4:width,height);
            downloads.SetBounds(x+width/2+4,line,width/2-4,height);
            setup.Invalidate();
        }
        void PaintSetup(object sender,PaintEventArgs e){
            var g=e.Graphics;
            int w=setup.Width,h=SetupSpace,x=entryBox.X,y=entryBox.Y,width=entryBox.Width;
            if(width<1 || w<1 || h<1)return;
            Landscape(g,setup.ClientRectangle);
            int heading=h<510?25:32;
            int brandTop=Math.Min(40,h/20);
            if(h>=340)TurnMark(g,new Rectangle(x,brandTop+6,34,34),RGB(Palette.Primary));
            if(h>=340)Ink(g,"Furrow",new Rectangle(x+48,brandTop,210,46),"Segoe UI",21,ForeColor,true);
            if(h>=300)Ink(g,"Connect to Silo",new Rectangle(x,y-heading-68,width,heading+24),DisplayFace,heading,ForeColor,true);
            Ink(g,"Server address",new Rectangle(x,y-36,width,28),"Segoe UI",14,RGB(Palette.AccentText),true);
            using(var box=Shape(entryBox,Math.Min(14,Corner)))
            using(var fill=new SolidBrush(address.BackColor))
            using(var edge=new Pen(RGB(address.Focused?Palette.Primary:Palette.Edge),2)){
                g.FillPath(fill,box);g.DrawPath(edge,box);
            }
            if(h>625)Ink(g,Hint(Keys.F4)+"   On-screen keyboard     ·     Enter   Connect",new Rectangle(x,h-86,width,36),"Segoe UI",16,RGB(Palette.Muted));
        }
    }
}
