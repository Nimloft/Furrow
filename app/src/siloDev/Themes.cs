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
            new Theme("Noir",  "#100f0e","#1e1b18","#322a22","#fff6e8","#c8bbaa","#f6c587","#483c30","#76452c","#211406"),
            new Theme("Lagoon","#05151e","#0c2733","#123b49","#e8fbff","#accfda","#75f0d5","#24505e","#076c87","#032728"),
            new Theme("Velvet","#180f1c","#2b1930","#452849","#fff0f5","#dbbcd2","#ffacc4","#603953","#823457","#310d24")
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

        void ApplyChrome()
        {
            var p=Palette;
            BackColor=web.DefaultBackgroundColor=RGB(p.Base);
            ForeColor=RGB(p.Text);
            splash.SetPalette(BackColor,RGB(p.Primary));
            address.BackColor=fallback.BackColor=RGB(p.Raised);
            address.ForeColor=fallback.ForeColor=ForeColor;
            connect.FlatStyle=FlatStyle.Flat;
            connect.FlatAppearance.BorderSize=0;
            connect.BackColor=RGB(p.Primary);
            connect.ForeColor=RGB(p.Ink);
            status.ForeColor=RGB(p.Muted);
        }

        // Only accept the three fixed choices from a user gesture on the current server.
        bool ThemeLink(string url)
        {
            Uri target;
            if(!Uri.TryCreate(url,UriKind.Absolute,out target) || !SameOrigin(server,target))return false;
            for(int i=0;i<themes.Length;i++){
                if(target.Fragment!="#furrow-theme-"+themes[i].Name)continue;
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
        void StyleMenu(ToolStrip menu)
        {
            menu.Renderer=new ToolStripProfessionalRenderer(new MenuColours(Palette)){RoundedEdges=false};
            menu.ForeColor=RGB(Palette.Text);
            menu.BackColor=RGB(Palette.Panel);
            foreach(ToolStripItem item in menu.Items){
                item.ForeColor=menu.ForeColor;
                var child=item as ToolStripMenuItem;
                if(child!=null && child.HasDropDownItems)StyleMenu(child.DropDown);
            }
        }
    }
}
