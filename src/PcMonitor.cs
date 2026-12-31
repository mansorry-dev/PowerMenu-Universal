using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PowerMenu {
    sealed class PeriodButton : PanelButton {
        public PeriodButton(string title):base("") {
            Text=title;Font=UI.FontAt(13,true);
        }
        public bool Active {
            get {return SelectedMode;}
            set {
                SelectedMode=value;
                AccessibleName=Text+(value?L.T(", выбран",", selected"):"");
                Invalidate();
            }
        }
        protected override void DrawContent(Graphics g) {
            TextRenderer.DrawText(g,Text,Font,ClientRectangle,Active?UI.Ink:UI.Muted,Center);
            if(!Active)return;
            using(var line=new Pen(UI.Accent,UI.Px(3))) {
                line.StartCap=line.EndCap=System.Drawing.Drawing2D.LineCap.Round;
                g.DrawLine(line,Width/2-UI.Px(11),Height-UI.Px(7),Width/2+UI.Px(11),Height-UI.Px(7));
            }
        }
    }

    sealed partial class PcMonitor : Form {
        readonly Options options;
        readonly LoadMeter meter=new LoadMeter();
        readonly Timer timer=new Timer {Interval=2000};
        readonly Label mode,updated,uptime,energy,price,details;
        readonly EnergyHistory history;
        readonly Label range,coverage;
        readonly PeriodButton[] periods=new PeriodButton[4];
        readonly Label[] readings=new Label[3];
        readonly Panel[] bars=new Panel[3];
        readonly double[] values={-1,-1,-1};
        bool busy;

        public PcMonitor(Options config) {
            options=config;
            history=config.History??new EnergyHistory(DateTime.UtcNow);
            UI.FormStyle(this,L.T("Мониторинг ПК","PC monitor"),488,604);
            UI.Label(this,L.T("Мониторинг ПК","PC monitor"),21,12,240,38,17,true);
            UI.Button(this,L.T("Графики и данные","Charts & details"),275,10,194,41,"\uE9D9").Click+=delegate {Details();};
            mode=UI.Label(this,"",22,51,444,26,10,true);
            mode.ForeColor=UI.Accent;
            string[] names={L.T("Процессор","Processor"),L.T("Видеокарта","Graphics"),L.T("Память","Memory")};
            for(int i=0;i<names.Length;i++) {
                int row=i,y=91+i*66;
                UI.Label(this,names[i],22,y,117,30,10.5f,true);
                readings[i]=UI.Label(this,L.T("Измеряем…","Measuring…"),142,y,324,30,10,false);
                readings[i].TextAlign=ContentAlignment.MiddleRight;
                readings[i].AccessibleName=names[i];
                var bar=new Panel {Bounds=UI.Box(23,y+36,442,6),BackColor=UI.Edge};
                bar.Paint+=delegate(object sender,PaintEventArgs e) {
                    if(values[row]<=0)return;
                    using(var fill=new SolidBrush(UI.Accent))
                        e.Graphics.FillRectangle(fill,0,0,(float)(bar.Width*Math.Min(100,values[row])/100),bar.Height);
                };
                Controls.Add(bar);bars[i]=bar;
            }
            string[] namesByPeriod={L.T("С включения","Since boot"),L.T("Сегодня","Today"),L.T("Неделя","Week"),L.T("Месяц","Month")};
            int[] edges={18,155,261,365,470};
            for(int i=0;i<periods.Length;i++) {
                int index=i;
                var button=new PeriodButton(namesByPeriod[i]) {Bounds=UI.Box(edges[i],271,edges[i+1]-edges[i],43)};
                button.Click+=delegate {SelectPeriod(index);};
                periods[i]=button;Controls.Add(button);
            }
            range=UI.Label(this,"",22,320,310,30,11,true);
            range.AccessibleName=L.T("Выбранный период","Selected period");
            var edit=UI.Button(this,L.T("Расчёт","Estimate"),338,319,132,36,"\uE713");
            edit.Click+=delegate {EditEstimate();};
            uptime=UI.Label(this,"",22,351,310,25,10,false);
            coverage=UI.Label(this,"",22,375,448,23,9,false);
            coverage.ForeColor=UI.Muted;
            UI.Label(this,L.T("Расход ПК","PC energy"),22,406,200,23,10,true);
            UI.Label(this,L.T("Стоимость","Cost"),254,406,210,23,10,true);
            energy=UI.Label(this,"…",22,430,225,38,15,true);
            price=UI.Label(this,"…",254,430,214,38,15,true);
            energy.ForeColor=price.ForeColor=UI.Accent;
            details=UI.Label(this,"",22,470,444,67,9.5f,false);
            details.ForeColor=UI.Muted;
            updated=UI.Label(this,L.T("Получаем данные…","Loading…"),22,546,310,40,9.5f,false);
            updated.ForeColor=UI.Muted;
            var close=UI.Button(this,L.T("Закрыть","Close"),344,546,125,40);
            close.DialogResult=DialogResult.Cancel;CancelButton=close;
            SelectPeriod(history.Period);
            timer.Tick+=RefreshData;
            Shown+=delegate {timer.Start();RefreshData(this,EventArgs.Empty);};
        }
        void SelectPeriod(int index) {
            history.Period=index;
            for(int i=0;i<periods.Length;i++)periods[i].Active=i==index;
            UpdateEstimate();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key) {
            if(key==Keys.Left || key==Keys.Right) {
                int i=Array.FindIndex(periods,b=>b.Focused);
                if(i>=0) {
                    int next=(i+(key==Keys.Right?1:3))%4;
                    periods[next].Focus();SelectPeriod(next);return true;
                }
            }
            return base.ProcessCmdKey(ref msg,key);
        }
        internal static decimal? Estimate(decimal hours,ulong? mj,int other,int whole) {
            if(whole>0)return hours*whole/1000m;
            if(!mj.HasValue)return null;
            return mj.Value/3600000000m+hours*other/1000m;
        }
        internal static string Duration(TimeSpan time) {
            return String.Format(L.T("{0} ч {1:00} мин {2:00} с","{0} h {1:00} min {2:00} s"),(long)time.TotalHours,time.Minutes,time.Seconds);
        }
        void UpdateEstimate() {
            DateTime now=DateTime.Now;
            int index=history.Period;
            var total=history.Total(index,now);
            DateTime from=index==0?history.Boot.ToLocalTime():EnergyHistory.StartDate(now,index);
            bool partial=index!=0 && history.First.ToLocalTime()>from;
            range.Text=index==0?L.T("С включения  ·  ","Since boot  ·  ")+from.ToString(L.T("dd.MM в HH:mm","dd MMM HH:mm")):
                index==1?L.T("Сегодня  ·  ","Today  ·  ")+from.ToString("dd.MM.yyyy"):
                index==2?L.T("Неделя  ·  ","Week  ·  ")+from.ToString("dd.MM")+" — "+from.AddDays(6).ToString("dd.MM"):
                L.T("Месяц  ·  ","Month  ·  ")+from.ToString("dd.MM")+" — "+from.AddMonths(1).AddDays(-1).ToString("dd.MM");
            uptime.Text=L.T("Без сна ","Awake ")+Duration(TimeSpan.FromTicks(total.Active));
            coverage.Text=partial?L.T("Данные с ","Data since ")+history.First.ToLocalTime().ToString(L.T("dd.MM в HH:mm","dd MMM HH:mm"))+L.T("  ·  Ранее замеров не было","  · No earlier samples"):
                index==0?L.T("Текущий сеанс до следующего включения или перезагрузки.","Current session until next boot or restart."):L.T("Учтены все записанные сеансы за выбранный период.","Includes all recorded sessions in this period.");
            ulong? mj=total.Missing && total.Millijoules==0?(ulong?)null:(ulong)total.Millijoules;
            decimal? kwh=Estimate(total.Active/(decimal)TimeSpan.TicksPerHour,mj,options.OtherWatts,options.EcoPcWatts);
            if(!kwh.HasValue) {
                energy.Text=price.Text="—";
                details.Text=L.T("Счётчик видеокарты недоступен. В разделе «Расчёт» укажите среднюю мощность всего ПК из розетки.","GPU counter unavailable. In Estimate, enter the average power drawn by the PC at the wall.");
                return;
            }
            decimal rub=kwh.Value*options.EcoRate;
            energy.Text=kwh.Value>0 && kwh.Value<0.0005m?L.T("< 0,001 кВт·ч","< 0.001 kWh"):"≈ "+kwh.Value.ToString("N3")+L.T(" кВт·ч"," kWh");
            price.Text=rub>0 && rub<0.005m?"< 0,01 ₽":"≈ "+Math.Round(rub,2,MidpointRounding.AwayFromZero).ToString("N2")+" ₽";
            string note=options.EcoPcWatts>0?"":total.Missing?L.T("Часть замеров NVIDIA отсутствует.","Some NVIDIA samples are missing."):total.Estimated?L.T("Часть расхода до замера оценена по мощности.","Usage before the first sample is estimated."):"";
            if(history.Fallback)note=L.T("Нет данных о загрузке. Учёт с запуска PowerMenu.","Boot time unknown. Tracking since PowerMenu started.");
            if(history.Warning!="")note=history.Warning;
            details.Text=L.T("Тариф ","Rate ")+options.EcoRate.ToString("F2")+L.T(" ₽/кВт·ч  ·  Без сна и гибернации\n"," ₽/kWh  ·  Excludes sleep and hibernation\n")+
                (options.EcoPcWatts>0?L.T("По заданной средней мощности всего ПК — ","Using average system power of ")+options.EcoPcWatts+L.T(" Вт."," W."):
                L.T("Оценка по счётчику NVIDIA + ","Estimate from NVIDIA counter + ")+options.OtherWatts+L.T(" Вт на остальной ПК."," W for the rest of the PC."))+"\n"+note;
        }
        static NumericUpDown Field(Form f,string label,int y,decimal value,int digits) {
            UI.Label(f,label,20,y,264,31,10,false);
            var n=new NumericUpDown {AccessibleName=label,Bounds=UI.Box(292,y+4,128,26),
                Maximum=digits==0?9999m:9999.99m,DecimalPlaces=digits,Increment=digits==0?1m:0.01m,
                Value=value,ForeColor=UI.Ink,BackColor=UI.Surface,BorderStyle=BorderStyle.FixedSingle};
            foreach(Control child in n.Controls)if(!(child is TextBoxBase))child.Paint+=Timers.PaintArrows;
            f.Controls.Add(n);return n;
        }
        void EditEstimate() {
            using(var f=new Form()) {
                UI.FormStyle(f,L.T("Мониторинг ПК","PC monitor"),444,390);
                UI.Label(f,L.T("Расчёт стоимости","Cost estimate"),20,10,400,40,16,true);
                var rate=Field(f,L.T("Тариф, ₽/кВт·ч","Rate, ₽/kWh"),59,options.EcoRate,2);
                UI.Label(f,L.T("8,90 ₽/кВт·ч — начальная оценка. Введите ставку из вашей квитанции.","8.90 ₽/kWh is a starting estimate. Enter your own rate from your bill."),20,96,400,47,9,false).ForeColor=UI.Muted;
                var whole=Field(f,L.T("Средняя мощность всего ПК, Вт","Average system power, W"),154,options.EcoPcWatts,0);
                UI.Label(f,L.T("Введите среднее значение с ваттметра или оставьте 0 для расчёта по счётчику видеокарты NVIDIA.","Enter your power meter average or leave 0 to use the NVIDIA energy counter."),20,190,405,49,9,false).ForeColor=UI.Muted;
                var other=Field(f,L.T("Остальной ПК без видеокарты, Вт","Other components excluding GPU, W"),240,options.OtherWatts,0);
                other.Enabled=whole.Value==0;
                whole.ValueChanged+=delegate {other.Enabled=whole.Value==0;};
                UI.Label(f,L.T("60 Вт — условная оценка для остальных компонентов и потерь питания. Смена значений пересчитает весь период.","60 W is an estimate for other components and conversion losses. Changes apply to the entire period."),20,277,402,48,9,false).ForeColor=UI.Muted;
                SettingsHub.Actions(f,331);
                if(f.ShowDialog(this)!=DialogResult.OK)return;
                decimal oldRate=options.EcoRate;
                int oldWhole=options.EcoPcWatts,oldOther=options.OtherWatts;
                options.EcoRate=rate.Value;options.EcoPcWatts=(int)whole.Value;options.OtherWatts=(int)other.Value;
                try {options.Save();UpdateEstimate();}
                catch(Exception e) {
                    options.EcoRate=oldRate;options.EcoPcWatts=oldWhole;options.OtherWatts=oldOther;
                    MessageBox.Show(this,e.Message,L.T("Расчёт стоимости","Cost estimate"));
                }
            }
        }
        async void RefreshData(object sender,EventArgs args) {
            if(busy || !Visible)return;
            busy=true;
            try {
                await Task.Run(()=>meter.Read());
                if(IsDisposed || !Visible)return;
                try {
                    Guid plan=Power.Active();
                    int i=options.Mode(plan);
                    mode.Text=L.T("Активный режим  ·  ","Active mode  ·  ")+(i<0?(Power.Name(plan)??L.T("Схема Windows","Windows plan")):i==3?options.Custom.Name:Power.Titles[i]);
                } catch(Exception) {mode.Text=L.T("Режим питания недоступен","Power mode unavailable");}
                readings[0].Text=meter.CpuText;
                readings[1].Text=meter.GpuText;
                readings[2].Text=meter.RamText;
                history.AddSample(meter);UpdateEstimate();
                if(plot!=null)plot.Add(meter);
                values[0]=meter.Cpu;values[1]=meter.Gpu;values[2]=meter.Ram;
                foreach(var bar in bars)bar.Invalidate();
                updated.Text=L.T("Обновлено в ","Updated at ")+DateTime.Now.ToString("HH:mm:ss")+L.T("   ·   каждые 2 с","   ·   every 2 s");
            } catch(Exception) {
                if(!IsDisposed)updated.Text=L.T("Не удалось обновить показания","Could not refresh readings");
            } finally {busy=false;}
        }
        protected override void Dispose(bool disposing) {
            if(disposing)timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
