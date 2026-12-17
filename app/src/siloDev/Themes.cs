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
            public string Variables {
                get { return "--fr-bg:"+Base+";--fr-panel:"+Panel+";--fr-raised:"+Raised+
                    ";--fr-text:"+Text+";--fr-muted:"+Muted+";--fr-key:"+Primary+
                    ";--fr-edge:"+Edge+";--fr-glow:"+Glow+";--fr-ink:"+Ink+";"; }
            }
        }
        static readonly Theme[] themes={
            new Theme("Press Play","#21204b","#312d68","#48418b","#fffbf2","#d3d2ff","#ffe24c","#6257b3","#7854c6","#21204b"),
            new Theme("Cassette","#ffee75","#fff5ac","#ff90a7","#221b31","#544050","#221b31","#221b31","#ff6b8d","#ffee75"),
            new Theme("Junction","#1c2038","#303554","#41486b","#f4f3ff","#cdd0ee","#bda8ff","#535b84","#645699","#1c2038"),
            new Theme("Panorama","#171e2b","#1c283c","#30435e","#ffffff","#c7d6e8","#b6dbff","#435674","#355b89","#101a29")
        };
        int themeIndex;
        bool themed=true;
        Theme Palette { get {return themes[themeIndex];} }
        static Color RGB(string hex){return ColorTranslator.FromHtml(hex);}

        void SelectTheme(int index)
        {
            themeIndex=index;
            themed=true;
            ApplyOptions(true);
        }

        Theme paintedTheme;
        void ApplyChrome()
        {
            var p=Palette;
            if(paintedTheme==p)return;
            paintedTheme=p;
            BackColor=web.DefaultBackgroundColor=RGB(p.Base);
            ForeColor=RGB(p.Text);
            address.BackColor=fallback.BackColor=RGB(p.Raised);
            address.ForeColor=fallback.ForeColor=ForeColor;
            connect.FlatStyle=FlatStyle.Flat;
            connect.FlatAppearance.BorderSize=0;
            connect.BackColor=RGB(p.Primary);
            connect.ForeColor=RGB(p.Ink);
            status.ForeColor=RGB(p.Muted);
            styleChoice.Text=p.Name+"    ▾";
            StyleAction(styleChoice,false);StyleAction(connect,true);StyleAction(downloads,false);
            setup.BackColor=BackColor;setup.Invalidate();
            if(hud!=null)hud.ApplyPalette();
            if(inspector!=null){inspector.BackColor=BackColor;inspector.ForeColor=ForeColor;}
            if(keyboard!=null){
                keyboard.BackColor=RGB(p.Panel);
                PaintKeys();
            }
            if(downloadPanel!=null)RefreshShelfTheme();
        }

        // Only accept the fixed choices from a user gesture on the current server.
        bool ThemeLink(string url)
        {
            Uri target;
            if(!Uri.TryCreate(url,UriKind.Absolute,out target) || !SameOrigin(server,target))return false;
            for(int i=0;i<themes.Length;i++){
                if(Uri.UnescapeDataString(target.Fragment)!="#furrow-theme-"+themes[i].Name)continue;
                SelectTheme(i);
                return true;
            }
            return false;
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
