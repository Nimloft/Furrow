using System;
using System.Drawing;
using System.Windows.Forms;
using System.Text.RegularExpressions;

namespace Furrow.SiloDev {
    internal sealed partial class Furrow {
        sealed class ToggleSwitch:CheckBox {
            readonly Theme colors;
            public ToggleSwitch(Theme theme){
                colors=theme;DoubleBuffered=true;FlatStyle=FlatStyle.Flat;
                ForeColor=RGB(theme.Text);Cursor=Cursors.Hand;UseMnemonic=false;
            }
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;
                // Flat checkboxes can skip the background pass and reuse another row's pixels.
                g.Clear(BackColor);
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                int x=Width-46,y=Height/2-10;
                using(var path=Shape(new Rectangle(x,y,38,20),10))
                using(var track=new SolidBrush(RGB(Checked?colors.Primary:colors.Raised)))
                using(var edge=new Pen(RGB(colors.Muted)))
                using(var thumb=new SolidBrush(RGB(Checked?colors.Ink:colors.Text))){
                    g.FillPath(track,path);
                    if(!Checked || Contrast(colors.Primary,colors.Panel)<3)g.DrawPath(edge,path);
                    g.FillEllipse(thumb,x+(Checked?21:3),y+3,14,14);
                }
                TextRenderer.DrawText(g,Text,Font,new Rectangle(4,0,x-8,Height),ForeColor,
                    TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
                if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle,ForeColor,BackColor);
            }
        }
        static bool ValidAccent(string hex){
            return hex!=null && Regex.IsMatch(hex,@"\A#[0-9a-fA-F]{6}\z");
        }
        static double Luminance(Color c){
            Func<double,double> linear=v=>v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);
            return .2126*linear(c.R/255d)+.7152*linear(c.G/255d)+.0722*linear(c.B/255d);
        }
        static string AccentInk(Color c){
            return Luminance(c)>.179?"#000000":"#ffffff";
        }
        static double Contrast(string a,string b){
            double x=Luminance(RGB(a))+.05,y=Luminance(RGB(b))+.05;
            return Math.Max(x,y)/Math.Min(x,y);
        }
        string PickAccent(Form owner){
            using(var picker=new Form{Text="Custom accent",StartPosition=FormStartPosition.CenterParent,
                FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,Font=Font,ClientSize=new Size(448,354),
                BackColor=RGB(Palette.Panel),ForeColor=RGB(Palette.Text)}){
                var panel=DialogContent(picker);
                var hex=new TextBox{Name="Hex",AccessibleName="Hex colour",Bounds=new Rectangle(28,36,128,30),
                    BorderStyle=BorderStyle.FixedSingle,BackColor=RGB(Palette.Raised),ForeColor=picker.ForeColor};
                var sample=new ActionButton{Text="Play",Enabled=true,TabStop=false,Bounds=new Rectangle(202,26,216,44)};
                StyleAction(sample,true);
                var cancel=ShelfButton("Cancel",picker.Close);
                var apply=ShelfButton("Apply",()=>picker.DialogResult=DialogResult.OK,true);
                cancel.AutoSize=apply.AutoSize=false;
                cancel.Bounds=new Rectangle(148,250,124,42);apply.Bounds=new Rectangle(278,250,140,42);
                picker.CancelButton=cancel;picker.AcceptButton=apply;
                panel.Controls.AddRange(new Control[]{hex,sample,cancel,apply});
                var channels=new TrackBar[3];
                for(int i=0;i<3;i++){
                    string label=new[]{"Red","Green","Blue"}[i];
                    int top=92+i*46;
                    panel.Controls.Add(new Label{Text=label,Bounds=new Rectangle(28,top,70,30)});
                    var bar=channels[i]=new TrackBar{AccessibleName=label,Maximum=255,TickStyle=TickStyle.None,
                        Bounds=new Rectangle(98,top-4,328,40),LargeChange=16};
                    bar.Scroll+=delegate{hex.Text=String.Format("#{0:X2}{1:X2}{2:X2}",channels[0].Value,channels[1].Value,channels[2].Value);};
                    panel.Controls.Add(bar);
                }
                hex.TextChanged+=delegate{
                    apply.Enabled=ValidAccent(hex.Text);
                    if(!apply.Enabled){sample.Text="Use #RRGGBB";return;}
                    var c=RGB(hex.Text);
                    sample.Text="Play";sample.BackColor=c;sample.ForeColor=RGB(AccentInk(c));
                    channels[0].Value=c.R;channels[1].Value=c.G;channels[2].Value=c.B;
                };
                hex.Text=ValidAccent(desktopPrefs.customAccent)?desktopPrefs.customAccent:Palette.Primary;
                return picker.ShowDialog(owner)==DialogResult.OK?hex.Text.ToUpperInvariant():null;
            }
        }
    }
}
