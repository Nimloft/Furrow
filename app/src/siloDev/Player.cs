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
                var previous=wasWatching?ItemFromRoute(server,watchPage):null;
                watchPage=IsWatch(core.Source)&&!PartyRoute(core.Source)?core.Source:null;
                if(localView==null){
                    miniButton.Visible=CanMini;
                    if(!CanMini)ExitMini();
                    if(episodesLeft>0 && !offlineSleep){
                        var next=watchPage==null?null:CurrentItem();
                        if(!Episode(next))CancelEpisodeSleep();
                        else if(previous!=next){
                            // Next Up can replace the video before its ended event is observed.
                            EpisodeFinished(previous,false);
                            countedEpisode=null;
                            if(IsDisposed)return;
                        }
                    }
                }
                if(previous!=null && previous!=(watchPage==null?null:CurrentItem()))ForgetNight();
                if(!wasWatching && watchPage!=null)BeginCinema();
                if(wasWatching && watchPage==null)EndCinema();
                if(homeServer!=null && watchPage==null && SameOrigin(server,new Uri(core.Source)))ReturnHome(core.Source);
            };
            FormClosing+=delegate{EndCinema();};
        }

        bool IsWatch(string source)
        {
            return ItemFromRoute(server, source) != null && new Uri(source).AbsolutePath.Contains("/watch/");
        }

    }
}
