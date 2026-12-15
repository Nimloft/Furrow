using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Windows.Media;
using Windows.Media.Playback;

namespace Furrow.SiloDev
{
    internal sealed partial class Furrow
    {
        bool passthrough, exclusive, matchRate;
        bool preferMpv;
        string layout = "auto";
        readonly string[] layouts = { "auto", "stereo", "5.1", "7.1" };

        void OutputMenu(ContextMenuStrip menu)
        {
            var output = new ToolStripMenuItem("mpv output");
            menu.Items.Add(output);
            output.DropDownItems.Add(new ToolStripMenuItem("Use mpv instead of Silo by default", null,
                delegate { preferMpv = !preferMpv; ApplyOptions(true); }) { Checked = preferMpv });
            output.DropDownItems.Add(new ToolStripMenuItem("Match fullscreen refresh rate", null,
                delegate { matchRate = !matchRate; ApplyOptions(true); }) { Checked = matchRate });
            output.DropDownItems.Add(new ToolStripMenuItem("Receiver passthrough (AC-3, E-AC-3, DTS, DTS-HD, TrueHD)", null,
                delegate { passthrough = !passthrough; ApplyOptions(true); }) { Checked = passthrough });
            output.DropDownItems.Add(new ToolStripMenuItem("Exclusive WASAPI audio", null,
                delegate { exclusive = !exclusive; ApplyOptions(true); }) { Checked = exclusive });
            var channels = new ToolStripMenuItem("PCM channel layout");
            foreach (var choice in layouts)
                channels.DropDownItems.Add(new ToolStripMenuItem(choice, null,
                    delegate { layout = choice; ApplyOptions(true); }) { Checked = choice == layout });
            output.DropDownItems.Add(channels);
        }

        void Option(string name, string value)
        {
            if (mpv_set_option_string(mpv, name, value) < 0) throw new InvalidOperationException(name);
        }

        void ConfigureOutput()
        {
            Option("vo", "gpu-next");
            Option("gpu-api", "d3d11");
            Option("gpu-context", "d3d11");
            Option("target-colorspace-hint", "auto");
            Option("hwdec", "auto-safe");
            Option("ao", "wasapi");
            if (exclusive) Option("audio-exclusive", "yes");
            if (passthrough) Option("audio-spdif", "ac3,eac3,dts,dts-hd,truehd");
            if (layout != "auto") Option("audio-channels", layout);
        }

        // A desktop MediaPlayer supplies the Windows transport session. mpv owns the audio.
        MediaPlayer transport;
        SystemMediaTransportControls controls;
        void AttachControls()
        {
            try {
                transport = new MediaPlayer();
                transport.CommandManager.IsEnabled = false;
                controls = transport.SystemMediaTransportControls;
                controls.IsPlayEnabled = controls.IsPauseEnabled = controls.IsStopEnabled = true;
                controls.IsFastForwardEnabled = controls.IsRewindEnabled = true;
                controls.ButtonPressed += MediaPressed;
                controls.DisplayUpdater.Type = MediaPlaybackType.Video;
                controls.DisplayUpdater.VideoProperties.Title = localMovie!=null?localMovie.title:web.CoreWebView2.DocumentTitle;
                controls.DisplayUpdater.Update();
                controls.IsEnabled = true;
                controls.PlaybackStatus = MediaPlaybackStatus.Playing;
            } catch (Exception) { DetachControls(); }
        }

        void DetachControls()
        {
            if (controls != null) {
                controls.ButtonPressed -= MediaPressed;
                controls.IsEnabled = false;
                controls = null;
            }
            if (transport != null) { transport.Dispose(); transport = null; }
        }

        void MediaPressed(SystemMediaTransportControls sender, SystemMediaTransportControlsButtonPressedEventArgs e)
        {
            var button = e.Button;
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(new Action(delegate {
                if (mpv == IntPtr.Zero || sender != controls) return;
                switch (button) {
                    case SystemMediaTransportControlsButton.Play: Command("set", "pause", "no"); break;
                    case SystemMediaTransportControlsButton.Pause: Command("set", "pause", "yes"); break;
                    case SystemMediaTransportControlsButton.Stop: FinishTitle(); break;
                    case SystemMediaTransportControlsButton.Rewind: Command("seek", "-10"); break;
                    case SystemMediaTransportControlsButton.FastForward: Command("seek", "10"); break;
                }
            }));
        }

        void Command(params string[] args)
        {
            Array.Resize(ref args, args.Length + 1);
            mpv_command(mpv, args);
        }

        protected override void WndProc(ref Message m)
        {
            if(TaskbarMessage(m)){m.Result=IntPtr.Zero;return;}
            if (m.Msg == 0x319 && mpv != IntPtr.Zero) {
                int cmd = (int)((m.LParam.ToInt64() >> 16) & 0xfff);
                if (cmd == 14) Command("cycle", "pause");
                else if (cmd == 46) Command("set", "pause", "no");
                else if (cmd == 47) Command("set", "pause", "yes");
                else if (cmd == 13) FinishTitle();
                else { base.WndProc(ref m); return; }
                m.Result = new IntPtr(1);
                return;
            }
            base.WndProc(ref m);
        }

        [StructLayout(LayoutKind.Explicit, Size = 220)]
        struct DisplayMode
        {
            [FieldOffset(68)] public ushort Size;
            [FieldOffset(72)] public int Fields;
            [FieldOffset(168)] public int Bits;
            [FieldOffset(172)] public int Width;
            [FieldOffset(176)] public int Height;
            [FieldOffset(180)] public int Flags;
            [FieldOffset(184)] public int Hertz;
        }
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern bool EnumDisplaySettings(string device, int mode, ref DisplayMode value);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern int ChangeDisplaySettingsEx(string device, ref DisplayMode mode, IntPtr hwnd, int flags, IntPtr param);
        string matchedDevice;
        DisplayMode previous;
        bool checkedRate;

        static double RateError(int hz, double fps)
        {
            if (fps < 10 || fps > 240 || hz < 20) return double.MaxValue;
            double multiple = Math.Round(hz / fps);
            if (multiple < 1) return double.MaxValue;
            double target = multiple * fps;
            // Windows labels fractional NTSC modes 23, 29, 59, 119, ...
            double actual = hz == 23 || hz == 29 || hz == 59 || hz == 119 ? (hz + 1) / 1.001 : hz;
            return Math.Abs(actual - target) / target;
        }

        void MatchDisplay(double fps)
        {
            if (!matchRate || FormBorderStyle != FormBorderStyle.None || checkedRate || !(fps >= 10 && fps <= 240)) return;
            checkedRate = true;
            var device = Screen.FromControl(this).DeviceName;
            previous = new DisplayMode { Size = 220 };
            if (!EnumDisplaySettings(device, -1, ref previous)) return;
            double best = RateError(previous.Hertz, fps);
            int selected = previous.Hertz;
            var candidate = new DisplayMode { Size = 220 };
            for (int i = 0; EnumDisplaySettings(device, i, ref candidate); i++) {
                if (previous.Width != candidate.Width || previous.Height != candidate.Height ||
                    previous.Bits != candidate.Bits || candidate.Flags != previous.Flags) continue;
                double error = RateError(candidate.Hertz, fps);
                if (error < best - 0.00001) { best = error; selected = candidate.Hertz; }
            }
            if (best > 0.002 || selected == previous.Hertz) return;
            var mode = previous;
            mode.Fields = 0x400000; // DM_DISPLAYFREQUENCY only
            mode.Hertz = selected;
            if (ChangeDisplaySettingsEx(device, ref mode, IntPtr.Zero, 2, IntPtr.Zero) == 0 &&
                ChangeDisplaySettingsEx(device, ref mode, IntPtr.Zero, 4, IntPtr.Zero) == 0)
                matchedDevice = device;
        }

        void RestoreDisplay()
        {
            checkedRate = false;
            if (matchedDevice == null) return;
            previous.Fields = 0x400000;
            if (ChangeDisplaySettingsEx(matchedDevice, ref previous, IntPtr.Zero, 0, IntPtr.Zero) != 0)
                Text = "Furrow | Check your Windows refresh rate";
            matchedDevice = null;
        }
    }
}
