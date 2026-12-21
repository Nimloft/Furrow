using System;
using System.Drawing;
using System.Windows.Forms;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow
    {
        sealed class Theme
        {
            public readonly string Name, Base, Panel, Raised, Text, Muted, Primary, Edge, Glow, Ink;
            public Theme(string name,string background,string panel,string raised,string text,string muted,
                         string primary,string edge,string glow,string ink)
            {
                Name=name;Base=background;Panel=panel;Raised=raised;Text=text;Muted=muted;
                Primary=primary;Edge=edge;Glow=glow;Ink=ink;
            }
            public string AccentText {
                get{return Contrast(Primary,Panel)>=4.5 && Contrast(Primary,Base)>=4.5?Primary:Text;}
            }
            public string Variables {
                get { return "--fr-bg:"+Base+";--fr-panel:"+Panel+";--fr-raised:"+Raised+
                    ";--fr-text:"+Text+";--fr-muted:"+Muted+";--fr-key:"+Primary+
                    ";--fr-link:"+AccentText+";--fr-edge:"+Edge+";--fr-glow:"+Glow+";--fr-ink:"+Ink+";"; }
            }
        }
        static readonly Theme Noir=new Theme("Noir","#000000","#111214","#1c1d20","#fafafa","#a1a1a4","#f2bc62","#2b2c30","#151619","#15100b");
        static readonly Theme Day=new Theme("Light","#f6f6f5","#ffffff","#e8e8e7","#17181a","#53575e","#805000","#d1d3d6","#fff4de","#ffffff");
        static readonly Theme Slate=new Theme("Slate","#151a23","#1d2430","#293342","#f4f7ff","#abbad0","#f2bc62","#384352","#252e3b","#101723");
        Theme selectedTheme=Noir;
        Theme Palette {get{return selectedTheme;}}
        void SelectTheme(){
            bool light=desktopPrefs.theme=="Light";
            if(desktopPrefs.theme=="Windows"){
                try{light=Convert.ToInt32(Microsoft.Win32.Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",0))==1;}
                catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}
            }
            var p=light?Day:desktopPrefs.theme=="Slate"?Slate:Noir;
            string key=desktopPrefs.accent=="Blue"?(light?"#1858ad":"#85baff"):
                desktopPrefs.accent=="Mint"?(light?"#006a50":"#65e4b4"):
                desktopPrefs.accent=="Lilac"?(light?"#7040a9":"#caacff"):p.Primary;
            bool custom=desktopPrefs.accent=="Custom" && ValidAccent(desktopPrefs.customAccent);
            if(custom)key=desktopPrefs.customAccent;
            selectedTheme=key==p.Primary?p:new Theme(p.Name,p.Base,p.Panel,p.Raised,p.Text,p.Muted,key,p.Edge,p.Glow,custom?AccentInk(RGB(key)):p.Ink);
        }
        bool themed=true;
        static Color RGB(string hex){return ColorTranslator.FromHtml(hex);}

        Theme paintedTheme;
        void ApplyChrome()
        {
            var p=Palette;
            if(paintedTheme==p)return;
            paintedTheme=p;StyleTransport();
            caption.BackColor=RGB(p.Base);
            foreach(Control control in caption.Controls){control.BackColor=caption.BackColor;control.ForeColor=RGB(p.Text);}
            caption.Invalidate();
            ApplyBrand(p);
            if(trayIcon!=null)ConfigureTray();
            if(miniBar!=null){
                miniBar.BackColor=RGB(p.Panel);
                foreach(Button button in miniBar.Controls)StyleAction(button,button.Text=="Play / pause");
            }
            if(stats!=null){stats.BackColor=RGB(p.Panel);stats.ForeColor=RGB(p.Text);}
            if(keepWatching!=null)StyleAction(keepWatching,true);
            BackColor=web.DefaultBackgroundColor=RGB(p.Base);
            ForeColor=RGB(p.Text);
            address.BackColor=RGB(p.Raised);
            address.ForeColor=ForeColor;
            connect.FlatStyle=FlatStyle.Flat;
            connect.FlatAppearance.BorderSize=0;
            connect.BackColor=RGB(p.Primary);
            connect.ForeColor=RGB(p.Ink);
            status.ForeColor=RGB(p.Muted);
            StyleAction(connect,true);StyleAction(downloads,false);
            setup.BackColor=BackColor;setup.Invalidate();
            if(keyboard!=null){
                keyboard.BackColor=RGB(p.Panel);
                PaintKeys();
            }
            if(downloadPanel!=null)RefreshShelfTheme();
        }

        sealed class MenuColours : ProfessionalColorTable
        {
            readonly Color panel,raised,border;
            public MenuColours(Theme p){panel=RGB(p.Panel);raised=RGB(p.Raised);border=RGB(p.Edge);}
            public override Color ToolStripDropDownBackground {get{return panel;}}
            public override Color MenuBorder {get{return border;}}
            public override Color MenuItemBorder {get{return raised;}}
            public override Color MenuItemSelected {get{return raised;}}
            public override Color ImageMarginGradientBegin {get{return panel;}}
            public override Color ImageMarginGradientMiddle {get{return panel;}}
            public override Color ImageMarginGradientEnd {get{return panel;}}
            public override Color CheckBackground {get{return raised;}}
            public override Color CheckSelectedBackground {get{return raised;}}
            public override Color SeparatorDark {get{return border;}}
            public override Color SeparatorLight {get{return panel;}}
        }
        sealed class ThemeRenderer:ToolStripProfessionalRenderer
        {
            readonly Color text,key,ink;
            readonly int corner;
            public ThemeRenderer(Theme theme,int radius):base(new MenuColours(theme)){
                RoundedEdges=false;
                text=RGB(theme.Text);key=RGB(theme.Primary);ink=RGB(theme.Ink);
                corner=Math.Min(radius,10);
            }
            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
                if(!e.Item.Selected || !e.Item.Enabled)return;
                var box=new Rectangle(3,1,e.Item.Width-6,e.Item.Height-2);
                if(box.Width<=0||box.Height<=0)return;
                var state=e.Graphics.Save();
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using(var brush=new SolidBrush(key))
                using(var path=Shape(box,corner))e.Graphics.FillPath(brush,path);
                e.Graphics.Restore(state);
            }
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
                if(e.Item.Enabled)e.TextColor=e.Item.Selected?ink:text;
                base.OnRenderItemText(e);
            }
            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){
                e.ArrowColor=e.Item.Selected?ink:text;
                base.OnRenderArrow(e);
            }
            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e){
                var box=e.ImageRectangle;
                using(var pen=new Pen(e.Item.Selected?ink:key,2))
                    e.Graphics.DrawLines(pen,new[]{new Point(box.Left+2,box.Top+box.Height/2),new Point(box.Left+box.Width/3,box.Bottom-3),new Point(box.Right-1,box.Top+2)});
            }
        }

        void StyleMenu(ToolStrip menu)
        {
#if SMOKE
            if(menu is ContextMenuStrip)testMenu=(ContextMenuStrip)menu;
#endif
            menu.Renderer=new ThemeRenderer(Palette,Corner);
            menu.ForeColor=RGB(Palette.Text);
            menu.BackColor=RGB(Palette.Panel);
            foreach(ToolStripItem item in menu.Items){
                item.ForeColor=menu.ForeColor;
                var child=item as ToolStripMenuItem;
                if(child==null)continue;
                child.Padding=new Padding(6,3,6,3);
                if(child.HasDropDownItems)StyleMenu(child.DropDown);
            }
        }
    }
}
