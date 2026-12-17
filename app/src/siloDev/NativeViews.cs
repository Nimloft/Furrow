using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow
    {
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
        int Corner {get{return Palette.Name=="Panorama"?28:Palette.Name=="Cassette"?0:16;}}
        string DisplayFace {get{return Palette.Name=="Cassette"?"Impact":Palette.Name=="Panorama"?"Georgia":Palette.Name=="Press Play"?"Arial Black":"Segoe UI";}}
        sealed class ActionButton:Button {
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
                    if(Focused||hot)g.DrawPath(edge,shape);
                }
                TextRenderer.DrawText(g,Text,Font,box,Enabled?ForeColor:Color.Gray,
                    TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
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

        // Vector artwork scales from the shelf header to the full connection screen.
        // Keep the left side clear for server input, status and library counts.
        void ThemeArt(Graphics g,int w,int h){
            var state=g.Save();
            float scale=Math.Min(w*.36f/400,h*.68f/240);
            bool banner=h<400;
            if(banner)scale=Math.Min(scale,(h-72)/320f);
            g.TranslateTransform(w*.77f,banner?29+h*.5f:h*.54f);
            g.ScaleTransform(scale,scale);
            using(var dark=new SolidBrush(RGB(Palette.Name=="Cassette"?Palette.Text:Palette.Base)))
            using(var key=new SolidBrush(RGB(Palette.Primary)))
            using(var mint=new SolidBrush(RGB("#a6f5d7")))
            using(var pink=new SolidBrush(RGB("#ff6b8d"))){
                if(Palette.Name=="Cassette"){
                    g.RotateTransform(-8);
                    g.FillRectangle(dark,-190,-108,392,236);
                    g.FillRectangle(pink,-184,-102,370,211);
                    g.FillRectangle(dark,-166,-82,334,151);
                    using(var paper=new SolidBrush(BackColor)){
                        g.FillRectangle(paper,-159,-75,320,48);
                        g.FillRectangle(paper,-49,7,98,23);
                        foreach(int x in new[]{-102,102}){
                            g.FillEllipse(paper,x-36,-17,72,72);
                            g.FillEllipse(dark,x-23,-4,46,46);
                            g.FillEllipse(pink,x-12,7,24,24);
                        }
                    }
                    g.FillRectangle(dark,-138,-56,178,8);
                    for(int i=0;i<3;i++)g.FillPolygon(pink,new[]{new Point(71+i*24,-36),new Point(83+i*24,-66),new Point(97+i*24,-66),new Point(85+i*24,-36)});
                    g.FillPolygon(dark,new[]{new Point(-122,110),new Point(-100,80),new Point(100,80),new Point(122,110)});
                }else if(Palette.Name=="Junction"){
                    using(var peach=new SolidBrush(RGB("#ffb691")))
                    using(var yellow=new SolidBrush(RGB("#f3de72")))
                    using(var left=Shape(new Rectangle(-188,-108,178,216),28))
                    using(var top=Shape(new Rectangle(2,-108,182,101),25))
                    using(var bottom=Shape(new Rectangle(2,6,182,102),25)){
                        g.FillPath(key,left);g.FillPath(peach,top);g.FillPath(yellow,bottom);
                        g.FillEllipse(mint,-159,-60,120,120);
                        g.FillPolygon(dark,new[]{new Point(-115,-31),new Point(-115,31),new Point(-68,0)});
                        var bars=new[]{23,40,58,34,53,29,14};
                        for(int i=0;i<bars.Length;i++){
                            int size=bars[i];
                            g.FillRectangle(dark,38+i*17,-58-size/2,9,size);
                        }
                        g.FillRectangle(dark,30,53,127,9);g.FillEllipse(dark,99,43,29,29);
                    }
                }else{
                    g.RotateTransform(-12);
                    using(var lilac=new SolidBrush(RGB("#c3a9ff")))
                    using(var cover=Shape(new Rectangle(-149,-107,298,214),32)){
                        g.TranslateTransform(45,0);g.FillPath(lilac,cover);
                        g.TranslateTransform(-44,0);g.FillPath(mint,cover);
                        g.TranslateTransform(-44,0);g.FillPath(pink,cover);
                        g.FillEllipse(dark,-80,-80,160,160);
                        g.FillPolygon(key,new[]{new Point(-24,-42),new Point(-24,42),new Point(43,0)});
                    }
                }
            }
            g.Restore(state);
        }

        void Landscape(Graphics g,Rectangle bounds){
            if(bounds.Width<2||bounds.Height<2)return;
            var saved=g.Save();
            g.SetClip(bounds,CombineMode.Intersect);
            g.TranslateTransform(bounds.X,bounds.Y);
            int w=bounds.Width,h=bounds.Height;
            var key=RGB(Palette.Primary);
            var sky=RGB(Palette.Glow);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            if(Palette.Name!="Panorama"){
                using(var bg=new LinearGradientBrush(new Rectangle(0,0,w,h),BackColor,RGB(Palette.Panel),12f))
                    g.FillRectangle(bg,0,0,w,h);
                if(w>=860 && g.ClipBounds.Right>w*.54f)ThemeArt(g,w,h);
                g.Restore(saved);
                return;
            }
            using(var fill=new LinearGradientBrush(new Rectangle(0,0,w,h),BackColor,sky,90f))g.FillRectangle(fill,0,0,w,h);
            var rng=new Random(147);
            using(var stars=new SolidBrush(Color.FromArgb(140,ForeColor)))
                for(int i=0;i<240;i++){
                    float size=(float)rng.NextDouble()*2+1;
                    g.FillEllipse(stars,rng.Next(w),rng.Next(Math.Max(1,h*2/3)),size,size);
                }
            int x=w*77/100,y=h*42/100,r=Math.Max(8,Math.Min(w/8,h/4));
            using(var haze=new SolidBrush(Color.FromArgb(14,key)))
                for(int i=2;i<=9;i++){int a=r+i*r/12;g.FillEllipse(haze,x-a,y-a,2*a,2*a);}
            using(var sun=new LinearGradientBrush(new Rectangle(x-r,y-r,2*r,2*r),key,sky,90f))g.FillEllipse(sun,x-r,y-r,2*r,2*r);
            var before=g.Save();
            g.TranslateTransform(x,y);g.RotateTransform(-19);
            using(var ring=new Pen(Color.FromArgb(155,ForeColor),1.5f)){
                g.DrawEllipse(ring,-2*r,-r/5,4*r,2*r/5);
                g.DrawArc(ring,-2*r-10,-r/5-4,4*r+20,2*r/5+8,1,152);
            }
            g.Restore(before);
            for(int layer=0;layer<5;layer++){
                var points=new PointF[124];
                for(int i=0;i<=120;i++){
                    double level=.58+.076*layer+.052*Math.Sin(i/6.4+layer*2)+.058*Math.Cos(i/11.1+layer)+rng.NextDouble()*.047;
                    points[i]=new PointF(w*i/120f,h*(float)level);
                }
                points[121]=new PointF(w,h);points[122]=new PointF(0,h);points[123]=points[0];
                using(var ridge=new SolidBrush(Color.FromArgb(70+layer*45,BackColor)))g.FillPolygon(ridge,points);
            }
            using(var fade=new LinearGradientBrush(new Rectangle(0,0,w,h),BackColor,Color.FromArgb(0,BackColor),0f)){
                fade.Blend=new Blend{Positions=new float[]{0,.33f,.72f,1},Factors=new float[]{0,0,1,1}};
                g.FillRectangle(fade,0,0,w,h);
            }
            g.Restore(saved);
        }

        readonly ActionButton styleChoice=new ActionButton();
        Rectangle entryBox;
        void BuildSetup(){
            setup.Dock=DockStyle.Fill;
            address.BorderStyle=BorderStyle.None;
            address.Font=new Font("Segoe UI",14);
            connect.Font=new Font("Segoe UI",13,FontStyle.Bold);
            address.AccessibleName="Silo server address";
            address.GotFocus+=delegate{setup.Invalidate(Rectangle.Inflate(entryBox,2,2));};
            address.LostFocus+=delegate{setup.Invalidate(Rectangle.Inflate(entryBox,2,2));};
            status.UseMnemonic=false;status.AutoEllipsis=true;
            status.BackColor=Color.Transparent;
            connect.Text="Connect   →";
            downloads=ShelfButton("Downloads",ShowDownloads);
            downloads.AutoSize=false;
            styleChoice.Click+=delegate{
                var menu=new ContextMenuStrip{Font=Font};
                for(int i=0;i<themes.Length;i++){
                    int index=i;
                    menu.Items.Add(new ToolStripMenuItem(themes[i].Name,null,delegate{SelectTheme(index);}){Checked=index==themeIndex});
                }
                StyleMenu(menu);menu.Closed+=delegate{BeginInvoke(new Action(menu.Dispose));};
                menu.Show(styleChoice,new Point(0,styleChoice.Height));
            };
            setup.Controls.AddRange(new Control[]{address,status,connect,downloads,styleChoice});
            setup.Paint+=PaintSetup;
            setup.Resize+=delegate{CenterSetup();};
        }
        void CenterSetup(){
            int w=setup.Width,h=setup.Height;
            if(w<400||h<260)return;
            int x=Math.Max(26,w/11),width=Math.Min(680,Math.Max(435,w*40/100));
            int top=h<510?Math.Min(h/2-14,h-174):h/2;
            int height=h<510?48:60;
            entryBox=new Rectangle(x,top,width,height);
            address.SetBounds(x+17,top+(height-address.PreferredHeight)/2,width-34,address.PreferredHeight);
            status.SetBounds(x,entryBox.Bottom+8,width,54);
            int line=entryBox.Bottom+65;
            connect.SetBounds(x,line,downloads.Visible?width/2-4:width,height);
            downloads.SetBounds(x+width/2+4,line,width/2-4,height);
            styleChoice.SetBounds(w-222,Math.Min(40,h/20),195,46);
            setup.Invalidate();
        }
        void PaintSetup(object sender,PaintEventArgs e){
            var g=e.Graphics;
            int w=setup.Width,h=setup.Height,x=entryBox.X,y=entryBox.Y,width=entryBox.Width;
            if(width<1 || w<1 || h<1)return;
            Landscape(g,setup.ClientRectangle);
            int heading=h<510?32:Math.Min(54,width/12);
            int brandTop=Math.Min(40,h/20);
            g.DrawIcon(Icon,new Rectangle(x,brandTop+4,38,38));
            Ink(g,"Furrow",new Rectangle(x+48,brandTop,210,46),"Segoe UI Black",27,ForeColor,true);
            Ink(g,"Connect to Silo",new Rectangle(x,y-heading-68,width,heading+24),DisplayFace,heading,ForeColor,true);
            Ink(g,"SERVER ADDRESS",new Rectangle(x,y-36,width,28),"Segoe UI",14,RGB(Palette.Primary),true);
            using(var box=Shape(entryBox,Math.Min(14,Corner)))
            using(var fill=new SolidBrush(address.BackColor))
            using(var edge=new Pen(RGB(address.Focused?Palette.Primary:Palette.Edge),2)){
                g.FillPath(fill,box);g.DrawPath(edge,box);
            }
            if(h>625)Ink(g,"F4   On-screen keyboard     ·     Enter   Connect",new Rectangle(x,h-86,width,36),"Segoe UI",16,RGB(Palette.Muted));
        }
    }
}