using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Furrow.SiloDev {
    // A remote control page for a phone on the same network. It is off until someone
    // opens it, stops with Furrow, and uses a new code each time. It knows a fixed list
    // of buttons and cannot read the Silo session, files or settings.
    internal sealed partial class Furrow {
        static readonly string[] RemoteKeys={"up","down","left","right","accept","back"};
        static readonly string[] RemoteActions={"toggle","rewind","forward","next","louder","quieter","subs"};
        sealed class RemoteServer {
            public TcpListener listener;
            public string host,session,page;
            public byte[] key;
            public string code;
            public int open;
            public readonly Dictionary<string,long> seen=new Dictionary<string,long>();
        }
        RemoteServer remote;
        static string RandomHex(int bytes){
            var b=new byte[bytes];using(var random=RandomNumberGenerator.Create())random.GetBytes(b);
            return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();
        }
        // A private address on an adapter that has a gateway, so virtual adapters are skipped.
        static IPAddress LocalAddress(){
            return System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
                .Where(x=>x.OperationalStatus==OperationalStatus.Up && x.NetworkInterfaceType!=NetworkInterfaceType.Loopback && x.NetworkInterfaceType!=NetworkInterfaceType.Tunnel)
                .Select(x=>x.GetIPProperties()).Where(x=>x.GatewayAddresses.Any(g=>g.Address.AddressFamily==AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)))
                .SelectMany(x=>x.UnicastAddresses).Select(x=>x.Address)
                .FirstOrDefault(x=>x.AddressFamily==AddressFamily.InterNetwork && LocalLamp(x.ToString()));
        }
        void StartRemote(IPAddress address){
            StopRemote();
            var r=new RemoteServer{listener=new TcpListener(address,0),session=RandomHex(8),code=RandomHex(16),page=Resource("Remote",false)};
            r.key=Encoding.ASCII.GetBytes(r.code);
            r.listener.Start(8);r.host=r.listener.LocalEndpoint.ToString();
            remote=r;
            Task.Run(()=>AcceptRemote(r));
            Log("Phone remote started.");
        }
        void StopRemote(){
            var r=remote;if(r==null)return;
            remote=null;r.listener.Stop();Log("Phone remote stopped.");
        }
        // The PC can get another address after sleep or on another network. The old code is dead then.
        static bool RemoteMoved(string host,IEnumerable<IPAddress> here){return !here.Any(x=>x.ToString()==host.Split(':')[0]);}
        static IEnumerable<IPAddress> HereNow(){
            return System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Where(x=>x.OperationalStatus==OperationalStatus.Up)
                .SelectMany(x=>x.GetIPProperties().UnicastAddresses).Select(x=>x.Address).Where(x=>x.AddressFamily==AddressFamily.InterNetwork).ToList();
        }
        string RemoteAddress {get{return remote==null?null:"http://"+remote.host+"/#"+remote.code;}}
        async Task AcceptRemote(RemoteServer r){
            for(;;){
                TcpClient client;
                try{client=await r.listener.AcceptTcpClientAsync();}
                catch(ObjectDisposedException){return;}
                catch(InvalidOperationException){return;}
                catch(SocketException){if(remote!=r)return;continue;}
                if(Interlocked.Increment(ref r.open)>12){Interlocked.Decrement(ref r.open);client.Close();continue;}
                var ignored=Task.Run(()=>{
                    try{using(client)ServeRemote(r,client);}
                    catch(IOException){}catch(SocketException){}catch(ObjectDisposedException){}catch(InvalidOperationException){}
                    finally{Interlocked.Decrement(ref r.open);}
                });
            }
        }
        void ServeRemote(RemoteServer r,TcpClient client){
            var peer=((IPEndPoint)client.Client.RemoteEndPoint).Address;
            if(!IPAddress.IsLoopback(peer) && !LocalLamp(peer.ToString()))return;
            client.ReceiveTimeout=client.SendTimeout=4000;
            var stream=client.GetStream();
            var started=DateTime.UtcNow;
            // Headers end at a blank line. Allow at most 8 KB and four seconds.
            var head=new StringBuilder();
            while(!(head.Length>=4 && head[head.Length-1]=='\n' && head[head.Length-2]=='\r' && head[head.Length-3]=='\n' && head[head.Length-4]=='\r')){
                int b=stream.ReadByte();
                if(b<0 || head.Length>8192 || (DateTime.UtcNow-started).TotalSeconds>4)return;
                head.Append((char)b);
            }
            var lines=head.ToString().Split(new[]{"\r\n"},StringSplitOptions.RemoveEmptyEntries);
            var request=lines[0].Split(' ');
            Func<string,string> header=name=>lines.Skip(1).Where(x=>x.StartsWith(name+":",StringComparison.OrdinalIgnoreCase)).Select(x=>x.Substring(name.Length+1).Trim()).FirstOrDefault();
            var origin=header("Origin");
            // Another website cannot use a name that points here, or send requests from its own page.
            if(request.Length!=3 || header("Host")!=r.host || (origin!=null && origin!="http://"+r.host)){Respond(stream,"403 Forbidden","text/plain","");return;}
            if(request[0]=="GET" && request[1]=="/"){Respond(stream,"200 OK","text/html; charset=utf-8",r.page);return;}
            if(request[0]!="POST"){Respond(stream,"404 Not Found","text/plain","");return;}
            if(request[1]=="/hello"){Respond(stream,"200 OK","application/json","{\"session\":\""+r.session+"\"}");return;}
            int length;
            if(request[1]!="/do" || !int.TryParse(header("Content-Length"),out length) || length<1 || length>300){Respond(stream,"404 Not Found","text/plain","");return;}
            var body=new byte[length];
            for(int at=0;at<length;){int n=stream.Read(body,at,length-at);if(n<=0 || (DateTime.UtcNow-started).TotalSeconds>4)return;at+=n;}
            var action=RemoteCommand(r,Encoding.ASCII.GetString(body));
            if(action==null){Respond(stream,"403 Forbidden","text/plain","");return;}
            var answer=new TaskCompletionSource<string>();
            BeginInvoke(new Action(()=>{
                try{if(remote==r)RunRemote(action);answer.TrySetResult(json.Serialize(new {title=nowTitle,seconds=nowSeconds,duration=nowDuration,paused=nowPaused}));}
                catch(Exception e){Log("Phone remote: "+e.Message);answer.TrySetResult("{}");}
            }));
            if(answer.Task.Wait(4000))Respond(stream,"200 OK","application/json",answer.Task.Result);
        }
        // Checks the signature and that the request was not sent before.
        static string RemoteCommand(RemoteServer r,string body){
            var parts=body.Split('|');long count;
            if(parts.Length!=4 || parts[0].Length!=16 || !long.TryParse(parts[1],out count) || count<1 ||
                !(parts[2]=="state" || RemoteKeys.Contains(parts[2]) || RemoteActions.Contains(parts[2])))return null;
            string expected,session=r.session;
            using(var hmac=new HMACSHA256(r.key))
                expected=BitConverter.ToString(hmac.ComputeHash(Encoding.ASCII.GetBytes(session+"|"+parts[0]+"|"+parts[1]+"|"+parts[2]))).Replace("-","").ToLowerInvariant();
            int different=expected.Length^parts[3].Length;
            for(int i=0;i<expected.Length && i<parts[3].Length;i++)different|=expected[i]^parts[3][i];
            if(different!=0)return null;
            lock(r.seen){
                long last;
                if(session!=r.session || r.seen.TryGetValue(parts[0],out last) && count<=last)return null;
                if(!r.seen.ContainsKey(parts[0]) && r.seen.Count>=200){
                    // Every page load counts as a new phone. A new session clears the list and
                    // ends every earlier signature. Open pages ask for it and carry on.
                    r.seen.Clear();r.session=RandomHex(8);return null;
                }
                r.seen[parts[0]]=count;
            }
            return parts[2];
        }
        void RunRemote(string action){
            if(action=="state" || IsDisposed)return;
            if(RemoteKeys.Contains(action)){
                // While something plays, the arrows seek and change volume as they do on a gamepad.
                PadAction(action);return;
            }
            PlayerAction(action);
        }
        static void Respond(Stream stream,string code,string type,string body){
            var data=Encoding.UTF8.GetBytes(body);
            var head=Encoding.ASCII.GetBytes("HTTP/1.1 "+code+"\r\nContent-Type: "+type+"\r\nContent-Length: "+data.Length+
                "\r\nConnection: close\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nReferrer-Policy: no-referrer"+
                "\r\nContent-Security-Policy: default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; connect-src 'self'; base-uri 'none'; form-action 'none'\r\n\r\n");
            stream.Write(head,0,head.Length);stream.Write(data,0,data.Length);stream.Flush();
        }
        void ShowRemote(){
            if(remote!=null && RemoteMoved(remote.host,HereNow()))StopRemote();
            if(remote==null){
                var address=LocalAddress();
                if(address==null){DesktopPrompt(this,"Connect this PC to your home network first.",AppName);return;}
                try{StartRemote(address);}
                catch(SocketException e){DesktopPrompt(this,"Could not start the remote. "+e.Message,AppName);return;}
            }
            using(var form=new Form{Text="Furrow   /   Phone remote",StartPosition=FormStartPosition.CenterParent,Font=Font,ClientSize=new Size(440,590)}){
                var content=DialogContent(form);
                var image=Qr.Draw(RemoteAddress,7);
                var picture=new PictureBox{Image=image,SizeMode=PictureBoxSizeMode.Zoom,Bounds=new Rectangle(76,20,288,288),AccessibleName="Code for the phone remote"};
                form.Disposed+=delegate{image.Dispose();};
                var note=new Label{Bounds=new Rectangle(28,322,384,130),Text="Scan this with your phone's camera. Both devices must be on the same Wi-Fi.\n\nIf Windows asks, allow Furrow on private networks. Only share this code with people you trust: anyone who has it can control Furrow until you turn the remote off."};
                var stop=ShelfButton("Turn off",()=>{StopRemote();form.Close();});
                var keep=ShelfButton("Keep it on",form.Close,true);
                stop.AutoSize=keep.AutoSize=false;stop.Bounds=new Rectangle(28,472,184,42);keep.Bounds=new Rectangle(228,472,184,42);
                content.Controls.AddRange(new Control[]{picture,note,stop,keep});
                form.ShowDialog(this);
            }
        }
    }
}
