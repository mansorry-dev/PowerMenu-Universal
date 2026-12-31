using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PowerMenu {
    partial class Tests {
        static void Center(Menu parent,string page){
            Exception failure=null;
            using(var t=new Timer{Interval=120}){
                t.Tick+=delegate{
                    t.Stop();
                    var f=Application.OpenForms.Cast<Form>().Last(x=>x!=parent && x.Visible);
                    try {
                        CheckLayout(f,page);
                        Assert(f.CancelButton!=null,"missing navigation");
                        if(page=="advanced")Assert(f.Controls.OfType<SectionButton>().Count()==6,"advanced tiles");
                        if(page=="fan")Assert(f.Controls.OfType<ComboBox>().Count()==4,"four fan presets");
                        if(page=="rgb")Assert(!f.Controls.OfType<Button>().Single(x=>x.Text==L.T("Подключить","Connect")).Enabled,"no device");
                        if(page=="hardware")Assert(f.Controls.OfType<Button>().Count(x=>!x.Enabled)==2,"inactive integrations");
                    }catch(Exception e){failure=e;}
                    finally{f.Close();}
                };
                t.Start();parent.CheckCenter(page);
            }
        }
        static void ColorCheck(){
            using(var f=new ColorEditor(0xe0591e,80)){
                Snap(f,"color");
                Assert(f.Hex.Text=="#E0591E" && f.Channels.Select(n=>(int)n.Value).SequenceEqual(new[]{224,89,30}),"color initial");
                foreach(var invalid in new[]{"","ff","FF00000","#GHIJKL","#12 ab4","##123456"}){
                    f.Hex.Text=invalid;
                    Assert(!f.SaveButton.Enabled && f.Rgb==0xe0591e,"invalid color");
                }
                f.Hex.Text="00aaff";
                Assert(f.SaveButton.Enabled && f.Rgb==0xaaff && f.Channels[1].Value==170,"hex input");
                f.Channels[0].Value=10;
                Assert(f.Hex.Text=="#0AAAFF","rgb update");
                f.Automatic.PerformClick();
                Assert(f.FollowDevice && !f.Level.Enabled && f.Rgb<0,"auto color");
                f.Controls.OfType<Button>().Single(x=>x.AccessibleName=="#E0591E").PerformClick();
                Assert(!f.FollowDevice && f.Rgb==0xe0591e && f.Level.Value==80 && f.Level.Enabled,"palette");
            }
        }
        static void DeviceTests(string temp,Options c){
            Assert(c.Theme=="" && !c.Links.UseRgb && !c.Links.UseFan,"v6 defaults");
            var worker=new LinkWorker();
            int commands=0;
            Action run=delegate{System.Threading.Interlocked.Increment(ref commands);};
            for(int i=0;i<50;i++)worker.Tick("1",run,()=>L.T("Готово","Done"));
            Assert(worker.Finish() && commands==1,"avoid repeated control");
            var d=new DeviceLinks{FanExe=Path.Combine(temp,"FanControl.exe"),RgbKey="test"};
            var folder=DeviceLinks.Folder(d.FanExe);Directory.CreateDirectory(folder);
            for(int i=0;i<4;i++){
                string file="Test "+i+".json";d.Presets[i]=file;
                File.WriteAllText(Path.Combine(folder,file),"{}");
                var cmd=d.Command(i);
                Assert(!cmd.UseShellExecute && cmd.Arguments=="-c \""+file+"\"" && cmd.WorkingDirectory==temp,"profile command");
            }
            foreach(string bad in new[]{null,"","..\\x.json","-c.json","a\".json","test.cmd","z.json:other.json"})
                Assert(!DeviceLinks.ValidName(bad),"invalid profile");
            c.Links=d;c.Theme="dark";c.Save();
            var copy=Options.Load();
            Assert(copy.Links.Presets.SequenceEqual(d.Presets) && copy.Links.UseRgb && copy.Theme=="dark","preferences saved");
            var exported=c.Portable();
            Assert(!exported.Links.UseRgb && !exported.Links.UseFan && exported.Theme=="","local exclusions");
            c.Links=new DeviceLinks();c.Theme="";c.Save();
            Assert(OpenDevice.Color(0xe0591e,100)==0x1e59e0 && OpenDevice.Color(-1,50)==0x808080,"SDK channel order");
            var server=new FakeRgb();
            string folder2=Path.Combine(temp,Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder2);
            var session=new RgbSession(folder2);
            string key=OpenDevice.Parse(0,server.Data()).Key;
            server.Direct=false;
            Assert(!OpenDevice.Parse(0,server.Data()).Direct,"reject non-Direct");
            server.Direct=true;
            server.Call(port=>session.Set(key,1,100,0xe0591e,port));
            Assert(server.Colors.All(v=>v==0x1e59e0) && session.Pending,"apply RGB");
            server.Call(port=>session.Set(key,-1,50,0,port));
            Assert(server.Colors.All(v=>v==0),"blackout");
            server.Colors[0]=1;
            try{server.Call(port=>session.Set(key,0,0,0,port));Assert(false,"conflict ignored");}
            catch(IOException){Assert(session.Pending && server.Colors[0]==1,"external change protected");}
            server.Colors[0]=0;
            server.Call(port=>new RgbSession(folder2).Set(key,0,0,0,port));
            Assert(!session.Pending && server.Colors.SequenceEqual(new uint[]{123,456}),"restart and restore");
            Directory.Delete(folder2);
        }
        // Minimal loopback SDK fixture. No connection to a system service or real controller.
        sealed class FakeRgb {
            internal uint[] Colors={123,456};
            internal bool Direct=true;
            static void Name(BinaryWriter w,string s){
                var b=Encoding.UTF8.GetBytes(s+"\0");w.Write((ushort)b.Length);w.Write(b);
            }
            internal byte[] Data(){
                using(var m=new MemoryStream())
                using(var w=new BinaryWriter(m)){
                    w.Write(0);w.Write(5);
                    foreach(var s in new[]{"Test","Vendor","RGB","V1","1","USB"})Name(w,s);
                    w.Write((ushort)1);w.Write(0);Name(w,Direct?"Direct":"Static");
                    w.Write(new byte[48]);w.Write((ushort)0);
                    w.Write((ushort)1);Name(w,"Zone");w.Write(new byte[16]);w.Write((ushort)0);
                    w.Write((ushort)2);Name(w,"A");w.Write(0);Name(w,"B");w.Write(1);
                    w.Write((ushort)2);foreach(uint color in Colors)w.Write(color);
                    m.Position=0;w.Write((int)m.Length);return m.ToArray();
                }
            }
            internal void Call(Action<int> test){
                var server=new TcpListener(IPAddress.Loopback,0);server.Start();
                var task=Task.Run(delegate{
                    using(var client=server.AcceptTcpClient()){
                        client.ReceiveTimeout=3000;client.NoDelay=true;
                        var s=client.GetStream();var r=new BinaryReader(s);var w=new BinaryWriter(s);
                        while(true){
                            int magic;
                            try{magic=r.ReadInt32();}catch(EndOfStreamException){break;}
                            if(magic!=0x4247524f || r.ReadInt32()!=0)throw new InvalidDataException();
                            int id=r.ReadInt32();byte[] input=r.ReadBytes(r.ReadInt32());byte[] output;
                            if(id==50)continue;
                            if(id==1050){
                                if(input.Length!=14 || BitConverter.ToInt32(input,0)!=14 || BitConverter.ToUInt16(input,4)!=2)throw new InvalidDataException();
                                Colors=new[]{BitConverter.ToUInt32(input,6),BitConverter.ToUInt32(input,10)};continue;
                            }
                            if(id==40 || id==1){
                                if(BitConverter.ToInt32(input,0)!=3)throw new InvalidDataException();
                                output=id==40?BitConverter.GetBytes(5):Data();
                            }else if(id==0)output=BitConverter.GetBytes(1);
                            else throw new InvalidDataException();
                            w.Write(magic);w.Write(0);w.Write(id);w.Write(output.Length);w.Write(output);w.Flush();
                        }
                    }
                });
                try{test(((IPEndPoint)server.LocalEndpoint).Port);}
                finally{server.Stop();if(!task.Wait(5000))throw new TimeoutException();}
            }
        }
    }
}
