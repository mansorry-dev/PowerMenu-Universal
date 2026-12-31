using System;
using System.IO;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

class Pack {
    [DllImport("urlmon.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
    static extern IntPtr CreateUri(string uri,uint flags,IntPtr reserved);
    [StructLayout(LayoutKind.Sequential)] struct Settings { public int Zip32; public IntPtr Hash; }
    [ComImport, Guid("beb94909-e451-438b-b5a7-d79e767b75d8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFactory { IWriter CreatePackageWriter(IStream output,ref Settings settings); }
    [ComImport, Guid("9099e33b-246f-41e4-881a-008eb613f858"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWriter {
        void AddPayloadFile([MarshalAs(UnmanagedType.LPWStr)] string name,[MarshalAs(UnmanagedType.LPWStr)] string mime,int compression,IStream input);
        void Close(IStream manifest);
    }
    [DllImport("shlwapi.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
    static extern IStream SHCreateStreamOnFileEx(string path,uint mode,uint attrs,bool create,IntPtr template);
    static IStream Open(string file,bool output=false) {
        return SHCreateStreamOnFileEx(Path.GetFullPath(file),output ? 0x1012u : 0x20u,0,output,IntPtr.Zero);
    }
    static void Main() {
        var factory=(IFactory)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("5842a140-ff9f-4166-8f5c-62f5b7b0c781")));
        var settings=new Settings {Hash=CreateUri("http://www.w3.org/2001/04/xmlenc#sha256",0,IntPtr.Zero)};
        var output=Open("PowerMenuLighting.msix",true);
        var writer=factory.CreatePackageWriter(output,ref settings);
        Marshal.Release(settings.Hash);
        using(var icon=new Icon(@"..\PowerMenu.ico",128,128))
        using(var original=Icon.FromHandle(icon.Handle).ToBitmap()) {
            foreach(int n in new[]{44,50,150}) {
                using(var bitmap=new Bitmap(original,n,n)) bitmap.Save("Icon"+n+".png",System.Drawing.Imaging.ImageFormat.Png);
            }
        }
        foreach(string file in new[]{"PowerMenuLights.exe","Icon44.png","Icon50.png","Icon150.png"}) {
            var stream=Open(file);
            writer.AddPayloadFile(file,file.EndsWith(".exe") ? "application/octet-stream" : "image/png",1,stream);
            Marshal.ReleaseComObject(stream);
        }
        var manifest=Open("AppxManifest.xml");
        writer.Close(manifest);
        Marshal.ReleaseComObject(manifest);
        Marshal.ReleaseComObject(writer);
        Marshal.ReleaseComObject(output);
    }
}
