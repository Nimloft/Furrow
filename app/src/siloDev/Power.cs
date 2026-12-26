using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Furrow.SiloDev {
    // Keep the PC awake while files transfer and, when asked, let it sleep afterwards.
    internal sealed partial class Furrow {
        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
        bool keptAwake,sleepAfterDownloads;
        int quietChecks;
        DateTime pcSleepAt;
        Button stayAwake;
        bool Transferring {get{return working && (transfer!=null || smartRunning) && !pausedTransfer;}}
        bool QueueWaiting(){
            if(shelf=="")return false;
            try{var plan=ReadQueue();return !plan.paused && plan.files.Any(x=>x.failures<3);}
            catch(Exception){return false;}
        }
        void PowerTick(){
            bool active=Transferring;
            if(sleepAfterDownloads && pausedTransfer && !working){SleepAfterDownloads(false);Notice("The PC will stay on because a download was paused.");}
            // A scheduled queue needs the PC awake only when someone asked for sleep afterwards.
            bool pending=sleepAfterDownloads && !active && QueueWaiting();
            bool awake=!desktopPrefs.allowSleep && (active || pending);
            if(awake!=keptAwake){
                keptAwake=awake;
                SetThreadExecutionState(awake?0x80000001u:0x80000000u);
            }
            if(!sleepAfterDownloads)return;
            if(active || pending || working || watchPage!=null || localView!=null){quietChecks=0;pcSleepAt=DateTime.MinValue;if(stayAwake!=null)stayAwake.Hide();return;}
            if(pcSleepAt==DateTime.MinValue){
                if(++quietChecks<5)return;
                pcSleepAt=DateTime.UtcNow.AddSeconds(60);
                Alert("Downloads finished. The PC will sleep in one minute.");
            }
            double left=(pcSleepAt-DateTime.UtcNow).TotalSeconds;
            if(left>0){
                if(stayAwake==null){
                    stayAwake=ShelfButton("",()=>SleepAfterDownloads(false),true);
                    stayAwake.AutoSize=false;stayAwake.Size=new System.Drawing.Size(330,40);Controls.Add(stayAwake);
                }
                StyleAction(stayAwake,true);
                stayAwake.Text="PC sleeps in "+Math.Ceiling(left)+"s   ·   Stay awake";
                stayAwake.Location=new System.Drawing.Point((ClientSize.Width-stayAwake.Width)/2,(caption.Visible?caption.Bottom:0)+14);
                stayAwake.Show();stayAwake.BringToFront();return;
            }
            SleepAfterDownloads(false);
            if(keptAwake){keptAwake=false;SetThreadExecutionState(0x80000000u);}
            Log("Downloads finished. Asking Windows to sleep.");
            suspend();
        }
#if SMOKE
        Action suspend=()=>{throw new InvalidOperationException("Unexpected sleep");};
#else
        readonly Action suspend=()=>Application.SetSuspendState(PowerState.Suspend,false,false);
#endif
        void SleepAfterDownloads(bool on){
            sleepAfterDownloads=on;quietChecks=0;pcSleepAt=DateTime.MinValue;
            if(stayAwake!=null)stayAwake.Hide();
        }
    }
}
