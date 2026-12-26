using System;
using System.Drawing;
using System.Text;

namespace Furrow.SiloDev {
    // A version 4, level L code: 33 modules wide and up to 78 bytes. Enough for one local address.
    internal static class Qr {
        const int Size=33,Data=80,Check=20;
        static byte Times(int a,int b){
            int r=0;
            for(int i=7;i>=0;i--){r=(r<<1)^((r>>7)*0x11D);r^=((b>>i)&1)*a;}
            return (byte)r;
        }
        internal static bool[,] Encode(string text){
            var raw=Encoding.UTF8.GetBytes(text);
            if(raw.Length>Data-2)throw new ArgumentException("Too long for this code.");
            var all=new byte[Data+Check];
            // Mode 0100, an 8-bit count, the bytes and a 0000 terminator.
            all[0]=(byte)(0x40|raw.Length>>4);all[1]=(byte)(raw.Length<<4);
            for(int i=0;i<raw.Length;i++){all[i+1]|=(byte)(raw[i]>>4);all[i+2]=(byte)(raw[i]<<4);}
            for(int i=raw.Length+2,n=0;i<Data;i++,n++)all[i]=(byte)(n%2==0?0xEC:0x11);
            var divisor=new byte[Check];divisor[Check-1]=1;int root=1;
            for(int i=0;i<Check;i++){
                for(int j=0;j<Check;j++){divisor[j]=Times(divisor[j],root);if(j+1<Check)divisor[j]^=divisor[j+1];}
                root=Times(root,2);
            }
            var rest=new byte[Check];
            for(int i=0;i<Data;i++){
                int factor=all[i]^rest[0];
                Array.Copy(rest,1,rest,0,Check-1);rest[Check-1]=0;
                for(int j=0;j<Check;j++)rest[j]^=Times(divisor[j],factor);
            }
            Array.Copy(rest,0,all,Data,Check);

            var dark=new bool[Size,Size];var fixedCell=new bool[Size,Size];
            Action<int,int,bool> set=(x,y,on)=>{dark[y,x]=on;fixedCell[y,x]=true;};
            for(int i=0;i<Size;i++){set(6,i,i%2==0);set(i,6,i%2==0);}
            foreach(var centre in new[]{new Point(3,3),new Point(Size-4,3),new Point(3,Size-4)})
                for(int dy=-4;dy<=4;dy++)for(int dx=-4;dx<=4;dx++){
                    int x=centre.X+dx,y=centre.Y+dy,ring=Math.Max(Math.Abs(dx),Math.Abs(dy));
                    if(x>=0 && x<Size && y>=0 && y<Size)set(x,y,ring!=2 && ring!=4);
                }
            for(int dy=-2;dy<=2;dy++)for(int dx=-2;dx<=2;dx++)set(26+dx,26+dy,Math.Max(Math.Abs(dx),Math.Abs(dy))!=1);
            // Level L with mask 0.
            int format=1<<3,left=format;
            for(int i=0;i<10;i++)left=(left<<1)^((left>>9)*0x537);
            int bits=(format<<10|left)^0x5412;
            Func<int,bool> bit=i=>((bits>>i)&1)!=0;
            for(int i=0;i<=5;i++)set(8,i,bit(i));
            set(8,7,bit(6));set(8,8,bit(7));set(7,8,bit(8));
            for(int i=9;i<15;i++)set(14-i,8,bit(i));
            for(int i=0;i<8;i++)set(Size-1-i,8,bit(i));
            for(int i=8;i<15;i++)set(8,Size-15+i,bit(i));
            set(8,Size-8,true);
            int at=0;
            for(int right=Size-1;right>=1;right-=2){
                if(right==6)right=5;
                for(int step=0;step<Size;step++)for(int j=0;j<2;j++){
                    int x=right-j,y=((right+1)&2)==0?Size-1-step:step;
                    if(fixedCell[y,x])continue;
                    bool on=at<all.Length*8 && ((all[at>>3]>>(7-(at&7)))&1)!=0;
                    at++;
                    dark[y,x]=on^((x+y)%2==0);
                }
            }
            return dark;
        }
        internal static Bitmap Draw(string text,int scale){
            var cells=Encode(text);int edge=(Size+8)*scale;
            var image=new Bitmap(edge,edge);
            using(var g=Graphics.FromImage(image)){
                g.Clear(Color.White);
                for(int y=0;y<Size;y++)for(int x=0;x<Size;x++)
                    if(cells[y,x])g.FillRectangle(Brushes.Black,(x+4)*scale,(y+4)*scale,scale,scale);
            }
            return image;
        }
    }
}
