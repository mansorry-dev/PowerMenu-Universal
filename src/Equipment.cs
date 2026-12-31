using System;
using System.Windows.Forms;
using System.Threading.Tasks;

namespace PowerMenu {
    sealed partial class Menu {
        int overrideFan=-1,lastFanMode=-1;
        string lastIssue="";
        void Lights(Form parent){
            var hw=Hardware.Current;
            var draft=config.Custom;
            while(true)
            using(var f=new LightEditor(draft,ApplyLighting))
            using(var tick=new Timer{Interval=1200}){
                Action refresh=delegate{
                    f.Black.Text=config.DarkNow?L.T("Снять затемнение","Restore lights"):L.T("Выключить всё","Lights out");
                    f.Black.Enabled=config.DarkNow || hw.AnyLight || hw.Pump;f.Black.Invalidate();
                    f.State.Text="RGB  "+(hw.OpenRgb?rgbWork.Status:hw.Rgb?lighting.Status:L.T("нет","n/a"))+"    ·    Palit  "+(hw.Palit?palit.Status:L.T("нет","n/a"))+
                        L.T("    ·    Экран  ","    · Display  ")+(hw.Pump?pump.Status:L.T("нет","n/a"))+(config.Blackout(DateTime.Now.Hour)?L.T("    ·    Затемнение","    · Lights out"):"");
                };
                f.Devices.Click+=delegate{
                    var pending=f.Draft();
                    DeviceCenter(f);hw=Hardware.Current;
                    draft=pending;
                    f.DialogResult=DialogResult.Retry;
                };
                f.Black.Click+=delegate {Blackout();refresh();};
                f.Rules.Click+=delegate {
                    using(var d=new EquipmentSettings(config)){
                        if(d.ShowDialog(f)!=DialogResult.OK)return;
                        bool l=config.EcoLightsOff,p=config.EcoPumpScreenOff,n=config.Night;
                        int s=config.NightStart,e=config.NightEnd;
                        config.EcoLightsOff=d.Lights.Checked;config.EcoPumpScreenOff=d.PumpScreen.Checked;
                        config.Night=d.Night.Checked;config.NightStart=(int)d.Start.Value;config.NightEnd=(int)d.End.Value;
                        SaveSection(f,delegate{config.EcoLightsOff=l;config.EcoPumpScreenOff=p;config.Night=n;config.NightStart=s;config.NightEnd=e;},i=>false);
                        refresh();
                    }
                };
                tick.Tick+=delegate{refresh();};refresh();tick.Start();
                if(f.ShowDialog(parent)!=DialogResult.Retry)break;
            }
        }
        void Blackout(){config.DarkNow=!config.DarkNow;if(!Persist())config.DarkNow=!config.DarkNow;SyncLighting();}
        static string FanTitle(int i){return i>=0 && i<3?new[]{L.T("Максимум","Maximum"),L.T("Нормально","Normal"),L.T("Тихо","Quiet")}[i]:L.T("нет данных","no data");}
        void Cooling(Form parent) {while(CoolingPage(parent)){} }
        bool CoolingPage(Form parent) {
            var h=Hardware.Current;
            bool external=h.ExternalFans;
            using(var f=Page(L.T("Охлаждение","Cooling"),502))
            using(var tick=new Timer{Interval=2300}){
                var actual=UI.Label(f,"",22,51,430,29,11,true);
                var temps=UI.Label(f,L.T("Измеряем…","Measuring…"),22,83,430,30,10,false);
                var fansText=new TextBox{ReadOnly=true,Multiline=true,Bounds=UI.Box(22,119,430,57),ForeColor=UI.Muted,
                    BackColor=UI.Paper,BorderStyle=BorderStyle.None,ScrollBars=ScrollBars.Vertical};
                f.Controls.Add(fansText);
                var enabled=Toggle(f,L.T("Переключать вентиляторы вместе с режимом","Sync fans with the power mode"),config.SyncGccFans,181);
                enabled.Enabled=external || h.Fans;
                var store=Toggle(f,L.T("Запомнить для «","Save for «")+config.Custom.Name+"»",false,217);
                var choices=new PeriodButton[4];
                var hint=UI.Label(f,"",22,303,430,54,9.5f,false);hint.ForeColor=UI.Muted;
                var helper=UI.Button(f,"",18,360,437,39);
                var warn=Toggle(f,L.T("Предупреждать при ЦП ≥ 90 °C или GPU ≥ 85 °C","Warn at CPU ≥ 90 °C or GPU ≥ 85 °C"),config.WarnHeat,404);
                warn.Click+=delegate{config.WarnHeat=warn.Checked;if(!Persist())warn.Checked=config.WarnHeat=!warn.Checked;};
                Action update=delegate{
                    int current=-1;
                    if(!external && h.Fans)try{current=GccFans.Read();}catch{}
                    actual.Text=external?"Fan Control  ·  "+fanWork.Status:!h.Fans?L.T("Доступен только мониторинг","Monitoring only"):"GCC  ·  "+FanTitle(current)+(fans.Starting?L.T("  ·  переключение…","  · switching…"):"");
                    helper.Text=external || !h.Fans?L.T("Оборудование","Hardware"):FanSetup.Installed?L.T("Удалить помощник GCC","Remove GCC helper"):L.T("Установить помощник GCC","Install GCC helper");
                    helper.Enabled=true;helper.Invalidate();
                    store.Enabled=(external || h.Fans) && enabled.Checked;
                    for(int i=0;i<4;i++){
                        choices[i].Enabled=store.Enabled && (external || FanSetup.Installed) && (!store.Checked || i!=0);
                        choices[i].Active=store.Checked?config.Custom.Fan==i-1:overrideFan==i-1;
                    }
                    hint.Text=external?L.T("Fan Control загружает назначенный профиль. Фактические обороты смотрите выше или в Fan Control.","Fan Control loads the assigned profile. Check actual RPM above or in Fan Control."):!h.Fans?L.T("Для управления вентиляторами подключите Fan Control в разделе «Оборудование».","Connect Fan Control in Hardware to control fans."):
                        store.Checked?L.T("Выберите профиль GCC для сохранения. Если режим активен, обороты изменятся сразу.","Select a GCC preset to save. Fan speeds change now if this profile is active."):
                        L.T("Авто следует режиму питания. Ручной выбор действует до его смены. Перезапуск GCC может изменить обороты помпы.","Auto follows the power mode. Overrides last until it changes. Restarting GCC can change pump speed.");
                };
                for(int i=0;i<4;i++){
                    int value=i-1;
                    var b=choices[i]=new PeriodButton(i==0?L.T("Авто","Auto"):FanTitle(value)){Bounds=UI.Box(18+i*110,254,109,43)};
                    b.Click+=delegate{
                        if(store.Checked){
                            int old=config.Custom.Fan;config.Custom.Fan=value;
                            if(!Persist())config.Custom.Fan=old;
                            if(config.Mode(Power.Active())==3)overrideFan=-1;
                        }else overrideFan=value;
                        fanWork.Retry();fans.Retry();SyncLighting();update();
                    };
                    f.Controls.Add(b);
                }
                enabled.Click+=delegate{
                    config.SyncGccFans=enabled.Checked;
                    if(!Persist())enabled.Checked=config.SyncGccFans=!enabled.Checked;
                    overrideFan=-1;store.Checked=false;fanWork.Retry();fans.Retry();SyncLighting();update();
                };
                store.CheckedChanged+=delegate{update();};
                helper.Click+=async delegate{
                    if(external || !h.Fans){DeviceCenter(f);f.DialogResult=DialogResult.Retry;return;}
                    if(config.SyncGccFans && FanSetup.Installed){MessageBox.Show(f,L.T("Сначала отключите синхронизацию вентиляторов.","Turn off fan sync first."));return;}
                    try {helper.Enabled=false;tick.Stop();await FanSetup.Change();fans.Retry();SyncLighting();}
                    catch(Exception e){if(!f.IsDisposed)MessageBox.Show(f,e.Message,"GCC");}
                    finally{if(!f.IsDisposed){update();tick.Start();}}
                };
                var meter=new LoadMeter();bool busy=false;
                Action read=async delegate{
                    if(busy)return;busy=true;
                    try{
                        var data=await Task.Run(delegate{meter.Read();return Sensors.Read();});
                        if(!f.IsDisposed){temps.Text=data.Temperatures(meter);fansText.Text=data.Rpm;update();}
                    }catch{if(!f.IsDisposed)temps.Text=L.T("Датчики недоступны","Sensors unavailable");}
                    finally{busy=false;}
                };
                Back(f,448);update();tick.Tick+=delegate{read();};f.Shown+=delegate{read();tick.Start();};return f.ShowDialog(parent)==DialogResult.Retry;
            }
        }
    }
}
