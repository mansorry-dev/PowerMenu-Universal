using System;
using System.Windows.Forms;

namespace PowerMenu {
    sealed class ProfileEditor : Form {
        public CustomProfile Result {get;private set;}
        readonly NumericUpDown screen,sleep,minimum,maximum,energy;
        readonly ComboBox boost;
        readonly CheckBox gpu;
        readonly CustomProfile original;
        NumericUpDown Number(string text,int x,int y,int value,int low,int high) {
            UI.Label(this,text,x,y,196,22,10,false);
            var n=new NumericUpDown {AccessibleName=text,Minimum=low,Maximum=high,Value=value,
                Bounds=UI.Box(x,y+26,195,28),BackColor=UI.Surface,ForeColor=UI.Ink,BorderStyle=BorderStyle.FixedSingle};
            foreach(Control child in n.Controls)
                if(!(child is TextBoxBase)) child.Paint+=Timers.PaintArrows;
            Controls.Add(n);
            return n;
        }
        ComboBox Choice(string text,int y,int value,params string[] items) {
            UI.Label(this,text,22,y,202,29,10,false);
            var b=new ComboBox {AccessibleName=text,DropDownStyle=ComboBoxStyle.DropDownList,
                FlatStyle=FlatStyle.Flat,Bounds=UI.Box(241,y+3,195,28),BackColor=UI.Surface,ForeColor=UI.Ink};
            b.Items.AddRange(items);b.SelectedIndex=value;
            Controls.Add(b);
            return b;
        }
        CheckBox Toggle(string title,int y,bool on) {
            var check=new CheckBox {Text=title,Checked=on,Bounds=UI.Box(22,y,414,30),ForeColor=UI.Ink};
            Controls.Add(check);
            return check;
        }
        public ProfileEditor(CustomProfile p,bool syncFans) {
            original=p;
            var hw=Hardware.Current;
            UI.FormStyle(this,"PowerMenu Universal v7.1",458,570);
            UI.Label(this,L.T("Пользовательский","Custom"),20,10,415,36,16,true);
            UI.Label(this,L.T("Для сети и батареи. 0 минут означает «никогда».","Applies on AC and battery. 0 minutes means never."),22,48,415,25,9.5f,false).ForeColor=UI.Muted;
            screen=Number(L.T("Отключить экран, мин","Display off, min"),22,81,p.Screen,0,10080);
            sleep=Number(L.T("Перейти в сон, мин","Sleep, min"),241,81,p.Sleep,0,10080);
            UI.Label(this,L.T("Процессор","Processor"),22,144,412,27,11,true).ForeColor=UI.Accent;
            minimum=Number(L.T("Минимум ЦП, %","Minimum CPU, %"),22,176,p.Minimum,0,100);
            maximum=Number(L.T("Максимум ЦП, %","Maximum CPU, %"),241,176,p.Maximum,1,100);
            energy=Number(L.T("Энергосбережение","Energy preference"),22,237,p.Energy,0,100);
            UI.Label(this,L.T("0 — производительность\n100 — экономия энергии","0 — performance\n100 — power saving"),241,244,198,45,9.5f,false).ForeColor=UI.Muted;
            boost=Choice(L.T("Ускорение ЦП","CPU boost"),299,p.Boost,L.T("Выключено","Disabled"),L.T("Обычное","Normal"),L.T("Агрессивное","Aggressive"));
            int y=341;
            if(hw.ExternalFans || hw.Fans || hw.AnyLight || hw.Pump || hw.Nvidia) {
                UI.Label(this,L.T("Оборудование","Hardware"),22,y,412,27,11,true).ForeColor=UI.Accent;
                y+=32;
            }
            if(hw.Fans || hw.ExternalFans){UI.Label(this,L.T("Вентиляторы настраиваются в «Охлаждении».","Manage fan presets in Cooling."),22,y,415,27,9.5f,false);y+=29;}
            if(hw.Nvidia) {gpu=Toggle(L.T("NVIDIA · максимальная производительность","NVIDIA · maximum performance"),y,p.Gpu);y+=31;}
            if(hw.AnyLight || hw.Pump) {
                UI.Label(this,L.T("Подсветка и экран помпы — в разделе «Подсветка».","Manage lights and pump display in Lighting."),22,y,415,28,9.5f,false).ForeColor=UI.Muted;
                y+=30;
            }
            UI.Label(this,L.T("Активный режим обновится сразу после сохранения.","Saving updates the active mode immediately."),22,y+6,419,28,9.5f,false).ForeColor=UI.Muted;
            y+=42;
            var cancel=UI.Button(this,L.T("Отмена","Cancel"),188,y,113,40);
            cancel.DialogResult=DialogResult.Cancel;CancelButton=cancel;
            var done=UI.Button(this,L.T("Сохранить","Save"),307,y,131,40);
            done.Click+=delegate {Confirm();};AcceptButton=done;
            ClientSize=UI.Box(0,0,458,y+57).Size;
        }
        void Confirm() {
            if(minimum.Value>maximum.Value) {
                MessageBox.Show(this,L.T("Минимум ЦП не может быть выше максимума.","Minimum CPU cannot exceed maximum."),L.T("Процессор","Processor"));
                minimum.Focus();return;
            }
            Result=original.Copy();
            Result.Screen=(int)screen.Value;Result.Sleep=(int)sleep.Value;
            Result.Minimum=(int)minimum.Value;Result.Maximum=(int)maximum.Value;
            Result.Energy=(int)energy.Value;Result.Boost=boost.SelectedIndex;

            if(gpu!=null)Result.Gpu=gpu.Checked;
            DialogResult=DialogResult.OK;
        }
    }
}
