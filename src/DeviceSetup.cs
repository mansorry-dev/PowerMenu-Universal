using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading.Tasks;

namespace PowerMenu {
    sealed partial class Menu {
        static void Help(Form f,string url){
            try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
            catch(Exception e){MessageBox.Show(f,e.Message);}
        }
        static ComboBox Choices(Form f,int y){
            var box=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,
                Bounds=UI.Box(179,y,337,32),DropDownWidth=UI.Px(385),BackColor=UI.Surface,ForeColor=UI.Ink};
            f.Controls.Add(box);return box;
        }
        // Settings are local to this PC and deliberately excluded from profile exports.
        async Task<bool> ChangeLinks(Form parent,DeviceLinks next,bool fan,bool rgb){
            if(changingDevices || fans.Starting){
                MessageBox.Show(parent,L.T("Дождитесь завершения переключения.","Wait for the current change to finish."));return false;
            }
            var old=config.Links;bool sync=config.SyncGccFans;
            changingDevices=true;parent.UseWaitCursor=true;
            FormClosingEventHandler guard=delegate(object s,FormClosingEventArgs e){e.Cancel=true;};
            parent.FormClosing+=guard;parent.Enabled=false;
            try{
                try{await Task.Run(()=>ReleaseLinks(fan,rgb));}
                catch(Exception error){
                    // An unavailable controller must not permanently lock the user into it.
                    if((fan && (next.UseFan || fanWork.Busy && !fanWork.Finish())) ||
                       (rgb && (next.UseRgb || rgbWork.Busy && !rgbWork.Finish())))throw;
                    string msg=error.GetBaseException().Message+Environment.NewLine+Environment.NewLine+
                        L.T("Не удалось восстановить исходное состояние. Отключить интеграцию и настроить устройство вручную в его программе?",
                            "Restore failed. Disconnect anyway and adjust the device manually in its own app?");
                    if(MessageBox.Show(parent,msg,L.T("Отключение","Disconnect"),MessageBoxButtons.YesNo,
                            MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return false;
                    if(rgb){openSession.Archive();rgbWork.Retry();}
                    if(fan){sentFan=false;fanWork.Retry();}
                }
                if(rgb){
                    var error=lighting.Sync(0);
                    if(error!=null)throw new IOException(error);
                }
                if(fan){
                    fans.Dispose();overrideFan=-1;
                    if(next.UseFan && !old.UseFan)next.PreviousSync=sync;
                    config.SyncGccFans=next.UseFan || (old.UseFan?old.PreviousSync:sync);
                    fans.Retry();
                }
                config.Links=next;
                config.Save();
                Hardware.Current.Configure(config);
                return true;
            }catch(Exception e){
                config.Links=old;config.SyncGccFans=sync;
                MessageBox.Show(parent,e.GetBaseException().Message,L.T("Не удалось изменить управление","Controller change failed"));
                return false;
            }finally{
                parent.FormClosing-=guard;parent.UseWaitCursor=false;parent.Enabled=true;
                changingDevices=false;SyncLighting();
            }
        }
        void FanSetupPage(Form owner){
            using(var f=Page(L.T("Профили Fan Control","Fan Control profiles"),534,540)){
                UI.Label(f,L.T("Запустите Fan Control. Выберите готовые профили с безопасными температурными кривыми. PowerMenu не калибрует вентиляторы и не задаёт обороты помпы.",
                    "Start Fan Control. Select existing profiles with safe temperature curves. PowerMenu does not calibrate fans or set pump speed."),22,55,496,75,10,false).ForeColor=UI.Muted;
                var fields=new ComboBox[4];
                string[] titles={Power.Titles[0],Power.Titles[1],Power.Titles[2],L.T("При возврате","On restore")};
                for(int i=0;i<4;i++){
                    int y=140+i*46;
                    UI.Label(f,titles[i],22,y,152,30,10,true);
                    fields[i]=Choices(f,y);fields[i].AccessibleName=titles[i];
                }
                var detected=UI.Label(f,"",22,329,496,65,9.5f,false);
                var approval=Toggle(f,L.T("Профили проверены, другие программы не управляют вентиляторами","Profiles tested, no other app controls the fans"),false,395);
                approval.Bounds=UI.Box(22,395,496,49);
                var site=UI.Button(f,L.T("Сайт Fan Control","Fan Control website"),18,469,165,42);
                site.Click+=delegate{Help(f,"https://getfancontrol.com/");};
                var ok=UI.Button(f,L.T("Подключить","Connect"),188,469,176,42);
                Back(f,469,389);
                var draft=config.Links.Copy();
                string path=DeviceLinks.RunningFan();
                try{
                    DeviceLinks.CheckFan(path);
                    var dir=DeviceLinks.Folder(path);
                    string[] names=Directory.GetFiles(dir,"*.json").Select(x=>Path.GetFileName(x)).Where(DeviceLinks.ValidName).OrderBy(x=>x).ToArray();
                    if(names.Length==0)throw new IOException(L.T("Сохраните профили в папке Configurations.","Save profiles in the Configurations folder."));
                    for(int i=0;i<4;i++){
                        fields[i].Items.AddRange(names);fields[i].SelectedIndex=Array.IndexOf(names,draft.Presets[i]);
                    }
                    detected.Text=L.T("Для возврата укажите профиль, активный до подключения. Команда отправляется через Fan Control при смене режима.","For restore, select the previously active profile. Fan Control receives a command when modes change.");
                }catch(Exception e){ok.Enabled=false;approval.Enabled=false;detected.Text=e.Message;detected.ForeColor=UI.Error;}
                ok.Click+=async delegate{
                    if(!approval.Checked || fields.Any(x=>x.SelectedIndex<0)){
                        detected.Text=L.T("Выберите все четыре профиля и подтвердите проверку.","Select all four profiles and confirm.");return;
                    }
                    try{
                        DeviceLinks.CheckFan(path);
                        draft.FanExe=path;draft.FanHash=DeviceLinks.Digest(path);
                        draft.Presets=fields.Select(x=>x.Text).ToArray();
                        if(await ChangeLinks(f,draft,true,false))f.Close();
                    }catch(Exception e){detected.Text=e.Message;}
                };
                f.ShowDialog(owner);
            }
        }
        void OpenSetupPage(Form owner){
            using(var f=Page(L.T("Подключение OpenRGB","Connect OpenRGB"),486,540)){
                UI.Label(f,L.T("В OpenRGB запустите сервер SDK на этом ПК (127.0.0.1, порт 6742). Установите режим Direct для одного устройства. Отключите управление этой зоной в других приложениях.",
                    "Start the OpenRGB SDK server on this PC (127.0.0.1, port 6742). Set one device to Direct mode. Disable other controllers for that zone."),22,56,496,80,10,false);
                var devices=new ListBox{Bounds=UI.Box(22,142,495,120),BackColor=UI.Surface,ForeColor=UI.Ink,HorizontalScrollbar=true,IntegralHeight=false,AccessibleName=L.T("Устройства","Devices")};
                f.Controls.Add(devices);
                var state=UI.Label(f,L.T("Поиск устройств…","Scanning…"),22,270,495,75,9.5f,false);
                var scan=UI.Button(f,L.T("Повторить поиск","Scan again"),18,353,222,41);
                var web=UI.Button(f,L.T("Сайт OpenRGB","OpenRGB website"),246,353,273,41);
                web.Click+=delegate{Help(f,"https://openrgb.org/");};
                var ok=UI.Button(f,L.T("Подключить","Connect"),184,421,191,41);ok.Enabled=false;
                Back(f,421,389);
                devices.SelectedIndexChanged+=delegate{
                    var d=devices.SelectedItem as OpenDevice;
                    ok.Enabled=false;state.ForeColor=UI.Error;
                    if(d==null)return;
                    if(!d.Direct)state.Text=L.T("Доступен только режим Direct. Выберите его в OpenRGB и повторите поиск.","Set Direct mode in OpenRGB, then scan again.");
                    else if(devices.Items.Cast<OpenDevice>().Count(x=>x.Key==d.Key)!=1)state.Text=L.T("Невозможно различить одинаковые устройства.","Device identity is ambiguous.");
                    else if((d.Type==1 && Hardware.Current.Palit) || (d.Type==0 && Hardware.Current.BoardRgb && DeviceLinks.Running("GCC")))
                        state.Text=L.T("Зона уже обслуживается GCC или ThunderMaster.","GCC or ThunderMaster already controls this device.");
                    else{
                        ok.Enabled=true;state.ForeColor=UI.Ink;
                        state.Text=L.T("Устройство заменит общую зону RGB. При выборе «Авто» восстановятся исходные цвета. Убедитесь, что другие программы не управляют этой зоной.",
                            "Replaces the shared RGB zone. Auto restores the original colors. Check that no other program controls this zone.");
                    }
                };
                Func<Task> find=async delegate{
                    scan.Enabled=ok.Enabled=false;devices.Items.Clear();
                    state.Text=L.T("Поиск устройств…","Scanning…");state.ForeColor=UI.Muted;
                    try{
                        var items=await Task.Run(delegate{using(var client=new OpenRgbClient())return client.Devices();});
                        if(f.IsDisposed)return;
                        devices.Items.AddRange(items.ToArray());
                        state.Text=items.Count==0?L.T("Устройства не обнаружены.","No devices detected."):L.T("Выберите устройство.","Select a device.");
                        devices.SelectedIndex=items.FindIndex(x=>x.Key==config.Links.RgbKey);
                    }catch(Exception e){if(!f.IsDisposed){state.ForeColor=UI.Error;state.Text=L.T("Проверьте сервер OpenRGB. ","Check the OpenRGB server. ")+e.Message;}}
                    finally{if(!f.IsDisposed)scan.Enabled=true;}
                };
                scan.Click+=async delegate{await find();};
#if !UI_TEST
                f.Shown+=async delegate{await find();};
#endif
                ok.Click+=async delegate{
                    var item=(OpenDevice)devices.SelectedItem;
                    var draft=config.Links.Copy();draft.RgbKey=item.Key;draft.RgbName=item.Name;
                    if(await ChangeLinks(f,draft,false,true))f.Close();
                };
                f.ShowDialog(owner);
            }
        }
        void DeviceCenter(Form owner,bool first=false){
            using(var f=Page(first?L.T("Шаг 2 из 2 · Оборудование","Step 2 of 2 · Hardware"):L.T("Оборудование","Hardware"),580,560)){
                var intro=UI.Label(f,L.T("Управление питанием доступно без дополнительных программ. Подключайте только один контроллер для каждого устройства.",
                    "Power modes work without extra software. Use one controller per device."),22,54,514,55,10,false);
                intro.ForeColor=UI.Muted;
                var fan=UI.Label(f,"",22,114,514,29,11,true);
                var fanStatus=UI.Label(f,"",22,146,514,40,9.5f,false);
                var pickFan=UI.Button(f,"Fan Control",18,191,256,40);
                var revertFan=UI.Button(f,L.T("Вернуть управление","Restore control"),279,191,260,40);
                var rgb=UI.Label(f,"",22,244,514,29,11,true);
                var rgbStatus=UI.Label(f,"",22,275,514,40,9.5f,false);
                var pickRgb=UI.Button(f,"OpenRGB",18,321,256,40);
                var revertRgb=UI.Button(f,L.T("Вернуть управление","Restore control"),279,321,260,40);
                var note=UI.Label(f,"",22,371,514,68,9.5f,false);
                var rescan=UI.Button(f,L.T("Повторить поиск","Scan again"),18,448,256,40,"\uE72C");
                var info=UI.Button(f,L.T("Совместимость","Compatibility"),279,448,260,40,"\uE946");
                var done=UI.Button(f,first?L.T("Завершить","Finish"):L.T("Назад","Back"),353,516,186,42,"\uE72B");
                done.DialogResult=DialogResult.Cancel;f.CancelButton=done;
                var native=UI.Button(f,"Windows Dynamic Lighting",18,516,325,42);
                Action update=delegate{
                    var h=Hardware.Current;var links=config.Links;
                    bool fc=DeviceLinks.Running("FanControl"),orgb=DeviceLinks.Running("OpenRGB"),gcc=DeviceLinks.Running("GCC");
                    fan.Text=L.T("Охлаждение  ·  ","Cooling  ·  ")+(links.UseFan?"Fan Control":h.Fans?"GIGABYTE Control Center":L.T("Мониторинг","Monitoring"));
                    fanStatus.Text=links.UseFan?fanWork.Status:fc?L.T("Fan Control запущен. Для подключения выберите профили.","Fan Control running. Select profiles to connect."):
                        L.T("Fan Control не запущен. Для подключения откройте программу.","Fan Control is not running. Start it to connect.");
                    rgb.Text=L.T("Подсветка  ·  ","Lighting  ·  ")+(links.UseRgb?"OpenRGB · "+links.RgbName:h.RgbId!=""?"Dynamic Lighting":h.BoardRgb?"GIGABYTE":L.T("Зона не выбрана","No zone selected"));
                    rgbStatus.Text=links.UseRgb?rgbWork.Status:orgb?L.T("OpenRGB запущен. Выберите устройство SDK.","OpenRGB running. Select an SDK device."):
                        L.T("OpenRGB не запущен. Доступно отдельное подключение.","OpenRGB is not running. Connection is optional.");
                    revertFan.Enabled=links.UseFan;revertRgb.Enabled=links.UseRgb;
                    native.Enabled=!links.UseRgb;
                    bool conflict=fc && gcc || orgb && (gcc || h.Palit);
                    note.ForeColor=conflict?UI.Error:UI.Muted;
                    note.Text=conflict?L.T("Возможен конфликт контроллеров. Проверьте, что GCC, Fan Control, OpenRGB и ThunderMaster не управляют одним устройством.",
                        "Possible conflict. Make sure GCC, Fan Control, OpenRGB and ThunderMaster do not control the same hardware."):
                        L.T("«Вернуть управление» восстанавливает выбранный профиль Fan Control или исходные цвета OpenRGB и отключает интеграцию.",
                            "Restore control applies the return fan profile or original OpenRGB colors and disconnects that integration.");
                };
                pickFan.Click+=delegate{FanSetupPage(f);update();};
                pickRgb.Click+=delegate{OpenSetupPage(f);update();};
                native.Click+=delegate{PickDevice(f);update();};
                info.Click+=delegate{Hardware.Current.Show(f,config,false,null);};
                revertFan.Click+=async delegate{var d=config.Links.Copy();d.FanExe=d.FanHash="";d.Presets=new string[4];await ChangeLinks(f,d,true,false);update();};
                revertRgb.Click+=async delegate{var d=config.Links.Copy();d.RgbKey=d.RgbName="";await ChangeLinks(f,d,false,true);update();};
                rescan.Click+=async delegate{
                    pickFan.Enabled=pickRgb.Enabled=revertFan.Enabled=revertRgb.Enabled=native.Enabled=rescan.Enabled=false;note.Text=L.T("Проверка устройств…","Checking devices…");
                    try{
                        var h=await Task.Run(()=>Hardware.Detect());
                        if(f.IsDisposed)return;
                        h.Configure(config);Hardware.Current=h;fanWork.Retry();rgbWork.Retry();fans.Retry();
                        SyncLighting();update();
                    }catch(Exception e){if(!f.IsDisposed)note.Text=e.Message;}
                    finally{if(!f.IsDisposed){
                        pickFan.Enabled=pickRgb.Enabled=rescan.Enabled=true;
                        revertFan.Enabled=config.Links.UseFan;revertRgb.Enabled=config.Links.UseRgb;native.Enabled=!config.Links.UseRgb;
                    }}
                };
                using(var refresh=new Timer{Interval=1600}){
                    refresh.Tick+=delegate{
                        if(config.Links.UseFan)fanStatus.Text=fanWork.Status;
                        if(config.Links.UseRgb)rgbStatus.Text=rgbWork.Status;
                    };
                    update();refresh.Start();f.ShowDialog(owner);
                }
            }
        }
    }
}
