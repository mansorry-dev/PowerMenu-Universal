using System;
using System.Threading;
using System.IO.MemoryMappedFiles;
using System.Diagnostics;
using PowerMenu;

class Agent {
    [MTAThread] static int Main(string[] args) {
        Guid session;
        int parentId;
        if(args.Length!=2 || !Guid.TryParse(args[0],out session) || !int.TryParse(args[1],out parentId)) return 1;
        try {
            using(var owner=Process.GetProcessById(parentId))
            using(var map=MemoryMappedFile.OpenExisting("PowerMenu.Lights."+session))
            using(var channel=map.CreateViewAccessor())
            using(var lamps=new Lamps()) {
                int length=channel.ReadInt32(16);
                if(length!=0 && length!=64)return 1;
                byte[] key=new byte[length];
                if(length>0)channel.ReadArray(20,key,0,length);
                lamps.Connect(System.Text.Encoding.ASCII.GetString(key));
                while(!owner.HasExited) {
                    int command=channel.ReadInt32(0);
                    if(command<1 || command>4)break;
                    channel.Write(4,lamps.Set(command==4?channel.ReadInt32(8):command==3?100:0,command==4?channel.ReadInt32(12):-1));
                    Thread.Sleep(450);
                }
            }
            return 0;
        } catch(Exception) {return 2;}
    }
}
