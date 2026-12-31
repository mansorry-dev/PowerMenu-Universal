using System;
using System.Collections.Generic;
using System.Threading;
using Windows.Devices.Enumeration;
using Windows.Devices.Lights;
using Windows.Foundation;

namespace PowerMenu {
    // Use on a worker thread. Release all controller objects on exit.
    sealed class Lamps : IDisposable {
        readonly Dictionary<LampArray,double> saved=new Dictionary<LampArray,double>();
        static T Wait<T>(IAsyncOperation<T> operation) {
            for(int i=0;i<100 && operation.Status==AsyncStatus.Started;i++) Thread.Sleep(20);
            if(operation.Status==AsyncStatus.Started) {
                operation.Cancel();
                throw new TimeoutException(L.T("Windows не ответила на запрос подсветки.","Windows did not respond to the lighting request."));
            }
            return operation.GetResults();
        }
        public static string Key(string id) {
            using(var hash=System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(id))).Replace("-","");
        }
        public static Dictionary<string,string> Choices(){
            var result=new Dictionary<string,string>();
            foreach(var device in Wait(DeviceInformation.FindAllAsync(LampArray.GetDeviceSelector()))){
                string id=device.Id.ToUpperInvariant();
                // Dedicated controllers must keep their separate integration.
                if(id.Contains("VID_048D&PID_5711") || id.Contains("VID_1569&PID_F330"))continue;
                result[Key(device.Id)]=device.Name;
            }
            return result;
        }
        public void Connect(string key) {
            foreach(var device in Wait(DeviceInformation.FindAllAsync(LampArray.GetDeviceSelector()))) {
                if(key!="" && Key(device.Id)!=key)continue;
                var lamp=Wait(LampArray.FromIdAsync(device.Id));
                if(lamp==null) continue;
                bool board=lamp.HardwareVendorId==0x048D && lamp.HardwareProductId==0x5711;
                if((key=="")==board && !(lamp.HardwareVendorId==0x1569 && lamp.HardwareProductId==0xF330))
                    saved.Add(lamp,lamp.BrightnessLevel);
            }
        }
        double? applied;
        public int Set(int percent,int rgb) {
            if(saved.Count!=1)return 0;
            foreach(var lamp in saved.Keys) {
                if(!lamp.IsConnected || !lamp.IsAvailable || !lamp.IsEnabled) return 0;
                if(percent<0 || percent>100 || rgb>0xffffff)return 0;
                applied=percent/100.0;
                if(rgb>=0 && percent>0)lamp.SetColor(Windows.UI.Color.FromArgb(255,(byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));
                lamp.BrightnessLevel=applied.Value;
                if(Math.Abs(lamp.BrightnessLevel-applied.Value)<0.01 && lamp.IsAvailable) return 1;
            }
            return 0;
        }
        public void Dispose() {
            foreach(var pair in saved) {
                try {
                    if(pair.Key.IsConnected && applied.HasValue && Math.Abs(pair.Key.BrightnessLevel-applied.Value)<0.01)
                        pair.Key.BrightnessLevel=pair.Value;
                } catch(Exception) { /* A disconnected device is released with the process. */ }
            }
            saved.Clear();
        }
    }
}
