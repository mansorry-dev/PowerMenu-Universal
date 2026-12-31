using System;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace PowerMenu {
    sealed partial class Menu {
        bool PickDevice(Form owner) {
            using(var f=Page(L.T("Устройство RGB","RGB device"),426,490)){
                var hw=Hardware.Current;
                var list=new ListBox{Bounds=UI.Box(22,64,443,151),BackColor=UI.Surface,ForeColor=UI.Ink,HorizontalScrollbar=true,IntegralHeight=false};
                f.Controls.Add(list);
                var keys=new List<string>{""};
                list.Items.Add(hw.BoardRgb?"GIGABYTE · RGB":L.T("Без устройства","No device"));
                var status=UI.Label(f,L.T("Поиск устройств…","Finding devices…"),22,219,445,50,9.5f,false);
                UI.Label(f,L.T("Выбор заменит общую зону для всех режимов. Для других устройств включите динамическое освещение в Windows. Доступ и цвет зависят от устройства.",
                    "Replaces the shared RGB zone for all modes. Enable Windows Dynamic Lighting for other devices. Access and color support vary."),22,275,445,77,9.5f,false);
                var save=UI.Button(f,L.T("Выбрать","Select"),183,362,145,42);
                Back(f,362,337);save.Enabled=false;
                list.SelectedIndexChanged+=delegate{save.Enabled=list.SelectedIndex>=0;};
                f.Shown+=async delegate{
                    try{
                        var devices=await Task.Run(()=>Lamps.Choices());
                        if(f.IsDisposed)return;
                        foreach(var pair in devices){keys.Add(pair.Key);list.Items.Add(pair.Value+"  ·  "+pair.Key.Substring(0,6));}
                        list.SelectedIndex=keys.IndexOf(hw.RgbId);
                        status.Text=list.SelectedIndex<0?L.T("Выбранное устройство отключено.","Selected device disconnected."):
                            L.T("Windows Dynamic Lighting. Выберите одну зону.","Windows Dynamic Lighting. Select one zone.");
                    }catch{if(!f.IsDisposed)status.Text=L.T("Поиск недоступен. Проверьте освещение Windows.","Scan failed. Check Windows lighting settings.");}
                };
                save.Click+=delegate{
                    var id=keys[list.SelectedIndex];if(hw.RgbId==id){f.Close();return;}
                    string old=config.RgbDevice;
                    config.RgbDevice=id;
                    if(!Persist()){config.RgbDevice=old;return;}
                    lighting.Sync(0);
                    hw.ChooseRgb(id);
                    SyncLighting();
                    f.DialogResult=DialogResult.OK;
                };
                return f.ShowDialog(owner)==DialogResult.OK;
            }
        }
    }
}
