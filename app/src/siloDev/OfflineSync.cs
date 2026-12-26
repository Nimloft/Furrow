using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Furrow.SiloDev {
    // Send progress made offline to Silo without waiting for Downloads to open.
    internal sealed partial class Furrow {
        bool syncing;
        DateTime syncAfter;
        // Returns how many titles still need to sync. One failure never holds up the rest.
        async Task<int> SyncProgress(string scope,string folder){
            int pending=0;
            foreach(var d in RecordsIn(folder).Where(x=>x.updated!=null).ToList()){
                if(IsDisposed || relocating)return pending;
                // The open title is still changing. It syncs after the player closes.
                if(localView!=null && localItem==d.item && folder==shelf)continue;
                var path=Path.Combine(folder,Hash(d.id)+".json");
                bool failed=false;
                try{
                    await Ask(scope,"sync",new {progress=new {media_item_id=d.item,position_ms=(long)(d.seconds*1000),
                        duration_ms=(long)(d.duration*1000),updated_at=d.updated}});
                    if(relocating)return pending;
                    // Keep anything watched while the request was in flight.
                    var current=ReadRecord(path);
                    if(current!=null && current.updated==d.updated){current.updated=null;SaveJson(path,current);}
                }catch(Exception e){
                    failed=true;pending++;Log("Progress sync will retry: "+e.Message);
                }
                if(failed && scope!=await SafeScope())return pending;
            }
            return pending;
        }
        async Task<string> SafeScope(){
            try{return await CurrentScope();}catch(InvalidOperationException){return "";}
        }
        async Task SyncInBackground(){
            if(syncing || relocating || !WebAvailable || web.CoreWebView2==null || DateTime.UtcNow<syncAfter)return;
            syncing=true;
            try{
                var scope=await SafeScope();
                if(IsDisposed || scope=="")return;
                if(await SyncProgress(scope,Path.Combine(DownloadRoot,Hash(scope)))>0)syncAfter=DateTime.UtcNow.AddMinutes(5);
            }catch(Exception e){if(!IsDisposed)Log("Progress sync: "+e.Message);}
            finally{syncing=false;}
        }
        void InstallProgressSync(){
            var timer=new Timer{Interval=20000};
            timer.Tick+=async delegate{
                timer.Interval=60000;
                await SyncInBackground();
            };
            FormClosed+=delegate{timer.Dispose();};
            timer.Start();
        }
    }
}
