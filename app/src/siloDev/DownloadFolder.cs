using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Furrow.SiloDev {
    // Choose where downloads are stored and move saved files there.
    // The old copies stay in place until every new copy is complete.
    internal sealed partial class Furrow {
        const string FolderName="Furrow Downloads";
        bool relocating;
        string DefaultRoot {get{return Path.Combine(home,"Downloads");}}
        string DownloadRoot {get{return string.IsNullOrEmpty(desktopPrefs.downloadFolder)?DefaultRoot:desktopPrefs.downloadFolder;}}

        static string LocalFolder(string path){
            try{
                if(string.IsNullOrEmpty(path) || path.StartsWith(@"\\") || !Path.IsPathRooted(path) || path.IndexOf(':')!=1)return null;
                return Path.GetFullPath(path);
            }catch(ArgumentException){return null;}
            catch(NotSupportedException){return null;}
            catch(PathTooLongException){return null;}
        }
        // Each profile owns one folder named with a hash. Ignore everything else.
        static string[] Shelves(string root){
            if(!Directory.Exists(root))return new string[0];
            return Directory.GetDirectories(root).Where(d=>Regex.IsMatch(Path.GetFileName(d),"^[0-9A-F]{64}$") &&
                Directory.EnumerateFiles(d).Any()).ToArray();
        }
        static bool Within(string path,string parent){
            return (path.TrimEnd('\\')+"\\").StartsWith(parent.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);
        }
        void CheckTarget(string source,string target){
            if(LocalFolder(target)==null)throw new InvalidOperationException("Choose a folder on a drive connected to this PC.");
            if(!target.Equals(DefaultRoot,StringComparison.OrdinalIgnoreCase) && Within(target,AppDomain.CurrentDomain.BaseDirectory))throw new InvalidOperationException("Choose a folder outside the Furrow program folder.");
            if(Within(target,source) || Within(source,target))throw new InvalidOperationException("Choose a folder that is separate from the current download folder.");
            if(!Directory.Exists(Path.GetPathRoot(target)))throw new InvalidOperationException("That drive is not connected.");
            if(Shelves(source).Length>0 && Shelves(target).Length>0)
                throw new InvalidOperationException("That folder already holds Furrow downloads. Choose another folder to avoid replacing them.");
        }
        static void RemoveEmpty(string folder){
            try{if(Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder);}
            catch(IOException){}catch(UnauthorizedAccessException){}
        }
        void SaveDownloadRoot(string target){
            var previous=desktopPrefs.downloadFolder;
            desktopPrefs.downloadFolder=target.Equals(DefaultRoot,StringComparison.OrdinalIgnoreCase)?null:target;
            // Unlike other preferences, a lost write here would hide the saved files.
            try{SaveJson(PreferencesPath,desktopPrefs);}
            catch{desktopPrefs.downloadFolder=previous;throw;}
        }

        // Returns false when some old copies could not be deleted.
        async Task<bool> MoveDownloads(string target,Action<string> report,Func<bool> stopped,bool copy=false){
            var source=DownloadRoot;
            target=Path.GetFullPath(target);
            CheckTarget(source,target);
            var folders=Shelves(source);
            Directory.CreateDirectory(target);
            bool clean=true;
            if(folders.Length==0)SaveDownloadRoot(target);
            else if(!copy && string.Equals(Path.GetPathRoot(source),Path.GetPathRoot(target),StringComparison.OrdinalIgnoreCase))RenameShelves(folders,target);
            else clean=await CopyShelves(folders,target,report,stopped);
            RemoveEmpty(source);
            if(shelf!="")shelf=Path.Combine(DownloadRoot,Path.GetFileName(shelf));
            return clean;
        }
        void RenameShelves(string[] folders,string target){
            var moved=new List<string[]>();
            try{
                foreach(var folder in folders){
                    var place=Path.Combine(target,Path.GetFileName(folder));
                    RemoveEmpty(place);
                    Directory.Move(folder,place);
                    moved.Add(new[]{folder,place});
                }
                SaveDownloadRoot(target);
            }catch{
                foreach(var pair in moved)Directory.Move(pair[1],pair[0]);
                throw;
            }
        }
        async Task<bool> CopyShelves(string[] folders,string target,Action<string> report,Func<bool> stopped){
            var files=folders.SelectMany(f=>new DirectoryInfo(f).GetFiles()).ToList();
            long total=files.Sum(f=>f.Length),done=0;
            var drive=new DriveInfo(Path.GetPathRoot(target));
            if(total>drive.AvailableFreeSpace)
                throw new IOException("Not enough free space. "+Storage(total)+" is needed and "+Storage(drive.AvailableFreeSpace)+" is free.");
            if(drive.DriveFormat.StartsWith("FAT",StringComparison.OrdinalIgnoreCase) && files.Any(f=>f.Length>=4294967295L))
                throw new IOException("This drive uses "+drive.DriveFormat+", which cannot store files over 4 GB. Choose an NTFS or exFAT drive.");
            var staged=folders.Select(f=>Path.Combine(target,Path.GetFileName(f)+".moving")).ToArray();
            var placed=new List<string>();
            try{
                foreach(var folder in staged){
                    if(Directory.Exists(folder))Directory.Delete(folder,true);
                    Directory.CreateDirectory(folder);
                }
                var buffer=new byte[1024*1024];
                foreach(var file in files){
                    var path=Path.Combine(target,file.Directory.Name+".moving",file.Name);
                    using(var input=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.Read,65536,true))
                    using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true)){
                        int count;
                        while((count=await input.ReadAsync(buffer,0,buffer.Length))>0){
                            if(stopped())throw new OperationCanceledException("Move stopped. Downloads are still in the original folder.");
                            await output.WriteAsync(buffer,0,count);
                            done+=count;
                            report("Moving "+Storage(done)+" of "+Storage(total)+"   ·   "+(total>0?(int)(done*100/total):100)+"%");
                        }
                        output.Flush(true);
                        if(output.Length!=file.Length)throw new IOException("A copied file is incomplete.");
                    }
                }
                if(stopped())throw new OperationCanceledException("Move stopped. Downloads are still in the original folder.");
                foreach(var folder in staged){
                    var place=folder.Substring(0,folder.Length-".moving".Length);
                    RemoveEmpty(place);
                    Directory.Move(folder,place);placed.Add(place);
                }
                SaveDownloadRoot(target);
            }catch{
                // Only folders made by this move are removed. The originals are untouched.
                foreach(var folder in staged.Concat(placed))
                    try{if(Directory.Exists(folder))Directory.Delete(folder,true);}
                    catch(IOException){}catch(UnauthorizedAccessException){}
                throw;
            }
            bool clean=true;
            foreach(var file in files)
                try{file.Delete();}
                catch(IOException){clean=false;}catch(UnauthorizedAccessException){clean=false;}
            foreach(var folder in folders)RemoveEmpty(folder);
            return clean;
        }

        void ChooseDownloadFolder(){
            using(var picker=new FolderBrowserDialog{Description="Choose where to save downloads. Furrow keeps them in a folder called “"+FolderName+"”.",
                ShowNewFolderButton=true}){
                if(Directory.Exists(DownloadRoot))picker.SelectedPath=DownloadRoot;
                if(picker.ShowDialog(this)!=DialogResult.OK)return;
                var target=picker.SelectedPath;
                if(!string.Equals(Path.GetFileName(target),FolderName,StringComparison.OrdinalIgnoreCase))target=Path.Combine(target,FolderName);
                RelocateDownloads(target);
            }
        }
        void RelocateDownloads(string target){
            if(target.Equals(DownloadRoot,StringComparison.OrdinalIgnoreCase))return;
            if(working || asking || syncing || localView!=null || relocating){
                DesktopPrompt(this,"Finish playback and pause any downloads first, then change the folder.",AppName);return;
            }
            try{
                CheckTarget(DownloadRoot,target);
                var files=Shelves(DownloadRoot).SelectMany(f=>new DirectoryInfo(f).GetFiles()).ToList();
                if(files.Count>0 && DesktopPrompt(this,"Move "+Storage(files.Sum(f=>f.Length))+" of downloads to this folder?\n"+target+
                    "\n\nThe current files stay in place until the copy is complete.","Download folder",true)!=DialogResult.Yes)return;
            }catch(Exception e){DesktopPrompt(this,e.Message,"Download folder");return;}
            Exception problem=null;
            bool finished=false,stop=false,clean=true;
            working=relocating=true;
            try{
                using(var dialog=new Form{Text="Moving downloads",Font=Font,ClientSize=new Size(480,150),StartPosition=FormStartPosition.CenterParent}){
                    var content=DialogContent(dialog);
                    var progress=new Label{Text="Preparing…",Bounds=new Rectangle(24,20,432,28)};
                    var cancel=ShelfButton("Stop moving",()=>{stop=true;});
                    cancel.AutoSize=false;cancel.Bounds=new Rectangle(306,62,150,38);
                    content.Controls.AddRange(new Control[]{progress,cancel});
                    dialog.FormClosing+=(s,e)=>{
                        if(finished || e.CloseReason==CloseReason.WindowsShutDown)return;
                        stop=true;e.Cancel=true;
                    };
                    dialog.Shown+=async delegate{
                        try{clean=await MoveDownloads(target,text=>{if(progress.Text!=text)progress.Text=text;},()=>stop);}
                        catch(Exception e){problem=e;}
                        finished=true;dialog.Close();
                    };
                    dialog.ShowDialog(this);
                }
            }finally{working=relocating=false;}
            if(IsDisposed)return;
            RenderLibrary();
            if(problem!=null){
                Log("Download folder: "+problem);
                DesktopPrompt(this,problem.Message,"Download folder");
            }else DesktopPrompt(this,"Downloads are now saved in\n"+DownloadRoot+(clean?"":"\n\nSome old copies could not be deleted. You can remove them from the previous folder."),"Download folder");
        }
    }
}
