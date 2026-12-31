using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace PowerMenu {
    // OpenRGB SDK v3. Only a selected controller already in Direct mode is written.
    // No detection commands, EEPROM saves, mode changes, or raw hardware access.
    sealed class OpenDevice {
        internal string Name,Key,Mode;
        internal int Index,Type;
        internal uint[] Colors;
        internal bool Direct {get{return Mode.Equals("Direct",StringComparison.OrdinalIgnoreCase) && Colors.Length>0;}}
        public override string ToString(){return Name+"  ·  "+Mode+"  ·  "+Key.Substring(0,6);}
        static string ReadName(BinaryReader r){
            int n=r.ReadUInt16();
            if(n==0)return "";
            if(n>4096)throw new InvalidDataException();
            byte[] b=r.ReadBytes(n);
            if(b.Length!=n || b[n-1]!=0)throw new InvalidDataException();
            return Encoding.UTF8.GetString(b,0,n-1).Trim();
        }
        internal static OpenDevice Parse(int index,byte[] bytes){
            using(var r=new BinaryReader(new MemoryStream(bytes))){
                if(r.ReadInt32()!=bytes.Length)throw new InvalidDataException();
                var d=new OpenDevice{Index=index,Type=r.ReadInt32(),Name=ReadName(r),Mode=""};
                string vendor=ReadName(r);
                ReadName(r);ReadName(r);
                d.Key=Lamps.Key(String.Join("\n",d.Type.ToString(),vendor,d.Name,ReadName(r),ReadName(r)));
                int modes=r.ReadUInt16(),active=r.ReadInt32();
                for(int i=0;i<modes;i++){
                    string mode=ReadName(r);
                    if(i==active)d.Mode=mode;
                    r.BaseStream.Position+=12*4; // value, flags, limits, speed, brightness, direction, color mode
                    int colors=r.ReadUInt16();r.BaseStream.Position+=4*colors;
                }
                int zones=r.ReadUInt16();
                for(int i=0;i<zones;i++){
                    ReadName(r);r.BaseStream.Position+=16;
                    int matrix=r.ReadUInt16();r.BaseStream.Position+=matrix;
                }
                int leds=r.ReadUInt16();
                for(int i=0;i<leds;i++){ReadName(r);r.ReadUInt32();}
                int count=r.ReadUInt16();
                if(count>16384 || r.BaseStream.Length-r.BaseStream.Position!=count*4L)throw new InvalidDataException();
                d.Colors=new uint[count];
                for(int i=0;i<count;i++)d.Colors[i]=r.ReadUInt32() & 0xffffff;
                return d;
            }
        }
        internal static uint Color(int rgb,int level){
            if(rgb<0)rgb=0xffffff;
            if(rgb>0xffffff || level<0 || level>100)throw new ArgumentOutOfRangeException();
            int r=((rgb>>16)*level+50)/100,g=(((rgb>>8)&255)*level+50)/100,b=((rgb&255)*level+50)/100;
            return (uint)(r|(g<<8)|(b<<16));
        }
    }

    sealed class OpenRgbClient : IDisposable {
        const int Magic=0x4247524f;
        readonly TcpClient socket=new TcpClient();
        readonly Stopwatch elapsed=Stopwatch.StartNew();
        readonly BinaryReader reader;
        readonly BinaryWriter writer;
        internal OpenRgbClient(int port=6742){
            try{
                var connect=socket.BeginConnect(IPAddress.Loopback,port,null,null);
                using(var wait=connect.AsyncWaitHandle)if(!wait.WaitOne(900))throw new TimeoutException();
                socket.EndConnect(connect);
                socket.SendTimeout=socket.ReceiveTimeout=1200;socket.NoDelay=true;
                var stream=socket.GetStream();
                reader=new BinaryReader(stream);writer=new BinaryWriter(stream);
                if(Number(Query(0,40,BitConverter.GetBytes(3)))<3)
                    throw new IOException(L.T("Требуется протокол OpenRGB SDK 3 или новее.","OpenRGB SDK protocol 3 or later required."));
                Send(0,50,Encoding.ASCII.GetBytes("PowerMenu Universal\0"));
            }catch{socket.Close();throw;}
        }
        static int Number(byte[] b){if(b.Length!=4)throw new InvalidDataException();return BitConverter.ToInt32(b,0);}
        void Send(int index,int id,byte[] data){
            if(elapsed.ElapsedMilliseconds>5000)throw new TimeoutException();
            writer.Write(Magic);writer.Write(index);writer.Write(id);writer.Write(data.Length);writer.Write(data);writer.Flush();
        }
        byte[] Query(int index,int id,byte[] data){
            Send(index,id,data);
            if(reader.ReadInt32()!=Magic || reader.ReadInt32()!=index || reader.ReadInt32()!=id)throw new IOException(
                L.T("Изменился список устройств. Повторите поиск.","Device list changed. Scan again."));
            int size=reader.ReadInt32();
            if(size<0 || size>1024*1024)throw new InvalidDataException();
            var bytes=reader.ReadBytes(size);
            if(bytes.Length!=size)throw new EndOfStreamException();
            return bytes;
        }
        OpenDevice Read(int i){return OpenDevice.Parse(i,Query(i,1,BitConverter.GetBytes(3)));}
        internal List<OpenDevice> Devices(){
            int count=Number(Query(0,0,new byte[0]));
            if(count<0 || count>128)throw new InvalidDataException();
            var all=new List<OpenDevice>();
            for(int i=0;i<count;i++)all.Add(Read(i));
            return all;
        }
        internal OpenDevice Find(string key){
            var devices=Devices().Where(item=>item.Key==key).ToArray();
            if(devices.Length!=1)throw new IOException(L.T("Не удалось однозначно определить устройство.","Selected device missing or ambiguous."));
            var d=devices[0];
            if(!d.Direct)throw new IOException(L.T("Выберите режим Direct в OpenRGB.","Select Direct mode in OpenRGB."));
            return d;
        }
        internal void Write(OpenDevice device,uint[] colors){
            var current=Read(device.Index);
            if(current.Key!=device.Key || !current.Direct || !current.Colors.SequenceEqual(device.Colors) || current.Colors.Length!=colors.Length)
                throw new IOException(L.T("Другой контроллер изменил подсветку.","Another controller changed the lighting."));
            using(var m=new MemoryStream())
            using(var w=new BinaryWriter(m)){
                w.Write(6+4*colors.Length);w.Write((ushort)colors.Length);
                foreach(uint c in colors)w.Write(c);
                Send(device.Index,1050,m.ToArray());
            }
            var check=Read(device.Index);
            if(check.Key!=device.Key || !check.Direct || !check.Colors.SequenceEqual(colors))
                throw new IOException(L.T("Цвет не подтверждён сервером.","Color was not confirmed by the server."));
        }
        public void Dispose(){socket.Close();}
    }

    // Snapshot one controller's LED vector before the first change. Keep it across crashes.
    sealed class RgbSession {
        readonly string file;
        public RgbSession(string folder){file=Path.Combine(folder,"openrgb-state.bin");}
        public bool Pending {get{return File.Exists(file);}}
        public void Archive(){
            if(Pending)File.Move(file,file+"."+Guid.NewGuid().ToString("N")+".bak");
        }
        public void Set(string key,int target,int level,int color,int port=6742){
            if(target==0 && !Pending)return;
            uint[] original=null;
            uint previous=0,next=0;
            if(Pending)using(var r=new BinaryReader(File.OpenRead(file))){
                if(r.ReadInt32()!=1 || r.ReadString()!=key)throw new IOException(L.T("Сначала восстановите прежнее устройство RGB.","Restore the previous RGB device first."));
                previous=r.ReadUInt32();next=r.ReadUInt32();
                int count=r.ReadUInt16();if(count>16384)throw new InvalidDataException();
                original=new uint[count];for(int i=0;i<count;i++)original[i]=r.ReadUInt32();
            }
            using(var client=new OpenRgbClient(port)){
                var device=client.Find(key);
                if((device.Type==1 && Hardware.Current.Palit) || (device.Type==0 && Hardware.Current.BoardRgb && DeviceLinks.Running("GCC")))
                    throw new IOException(L.T("Конфликт с фирменной утилитой RGB.","Conflict with the vendor RGB utility."));
                if(original!=null){
                    if(original.Length!=device.Colors.Length)throw new InvalidDataException();
                    if(!device.Colors.SequenceEqual(original) && !device.Colors.All(v=>v==previous) && !device.Colors.All(v=>v==next))
                        throw new IOException(L.T("Цвет изменён извне. Проверьте OpenRGB.","Lighting changed externally. Check OpenRGB."));
                }
                if(target==0){
                    if(!original.SequenceEqual(device.Colors))client.Write(device,original);
                    File.Delete(file);return;
                }
                original=original??device.Colors;
                uint wanted=OpenDevice.Color(color,target<0?0:level);
                string temp=file+".tmp";
                using(var w=new BinaryWriter(File.Create(temp))){
                    w.Write(1);w.Write(key);w.Write(device.Colors[0]);w.Write(wanted);w.Write((ushort)original.Length);
                    foreach(var c in original)w.Write(c);
                }
                if(Pending)File.Replace(temp,file,null);else File.Move(temp,file);
                client.Write(device,Enumerable.Repeat(wanted,original.Length).ToArray());
            }
        }
    }
}
