using System;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow
    {
        string watchPage;

        void SleepLanding()
        {
            // Back can lead to another playing episode or channel.
            var core=web.CoreWebView2;
            if(core==null || !IsWatch(core.Source))return;
            var target=new UriBuilder(core.Source){Query="",Fragment=""};
            target.Path=target.Path.Replace("/watch/","/item/");
            core.Navigate(target.Uri.AbsoluteUri);
        }

        internal static bool PartyRoute(string source)
        {
            Uri uri;
            if(!Uri.TryCreate(source,UriKind.Absolute,out uri))return false;
            return Regex.IsMatch(uri.AbsolutePath+uri.Query+uri.Fragment,
                @"(?:^|[/?&#])(?:watch[-_]?party|watch[-_]?together|party)(?:[-_]?id)?(?:[=/&#?]|$)",RegexOptions.IgnoreCase);
        }

        // Silo owns playback, profile preferences, track selection and the
        // end-of-episode decision. Never intercept a media URL or replace its clock.
        void ObservePlayer(CoreWebView2 core)
        {
            core.SourceChanged += (sender, change) => {
                CloseKeyboard();
                bool wasWatching=watchPage!=null;
                watchPage=IsWatch(core.Source)&&!PartyRoute(core.Source)?core.Source:null;
                if(!wasWatching && watchPage!=null)BeginCinema();
                if(wasWatching && watchPage==null)EndCinema();
            };
            FormClosing+=delegate{EndCinema();};
        }

        bool IsWatch(string source)
        {
            return ItemFromRoute(server, source) != null && new Uri(source).AbsolutePath.Contains("/watch/");
        }

    }
}