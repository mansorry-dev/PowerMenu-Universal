using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace PowerMenu {
    // Keep channel values independent from the brightness sent to the controller.
    sealed class ColorEditor : Form {
        internal readonly TextBox Hex;
        internal readonly NumericUpDown[] Channels=new NumericUpDown[3];
        internal readonly PanelButton SaveButton;
        internal readonly PeriodButton Automatic;
        internal readonly TrackBar Level;
        internal int Rgb {get;private set;}
        internal bool FollowDevice {get;private set;}
        readonly Panel preview;
        readonly Label description,percent;
        bool updating;
        internal static bool ParseHex(string s,out int result){
            s=(s??"").Trim();
            if(s.StartsWith("#"))s=s.Substring(1);
            result=0;
            if(s.Length!=6)return false;
            foreach(char c in s)if(!Uri.IsHexDigit(c))return false;
            return int.TryParse(s,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out result);
        }
        void SelectColor(int rgb,bool writeHex){
            updating=true;
            try {
                Rgb=rgb;FollowDevice=rgb<0;
                int value=FollowDevice?0xffffff:rgb;
                preview.BackColor=FollowDevice?UI.Surface:Color.FromArgb(value|unchecked((int)0xff000000));
                if(writeHex)Hex.Text=FollowDevice?"":"#"+value.ToString("X6");
                for(int i=0;i<3;i++)Channels[i].Value=(value>>(16-8*i))&255;
                SaveButton.Enabled=true;
                Automatic.Active=FollowDevice;Automatic.Invalidate();
                description.ForeColor=UI.Muted;
                description.Text=FollowDevice?L.T("Управление будет возвращено контроллеру. Выберите цвет для изменения яркости.","Control will return to the device. Select a color to adjust brightness."):
                    L.T("Изменения вступят в силу после нажатия «Применить» в разделе «Подсветка».","Select Apply in Lighting to activate the changes.");
                Level.Enabled=!FollowDevice;
                percent.Text=FollowDevice?L.T("Авто","Auto"):Level.Value+"%";
            }finally{updating=false;}
        }
        public ColorEditor(int rgb,int brightness){
            UI.FormStyle(this,L.T("Цвет и яркость","Color & brightness"),492,485);
            UI.Label(this,L.T("Цвет и яркость","Color & brightness"),21,9,306,39,16,true);
            Automatic=new PeriodButton(L.T("Авто","Auto")){Bounds=UI.Box(350,10,122,38)};Controls.Add(Automatic);
            preview=new Panel {Bounds=UI.Box(22,65,123,110),BorderStyle=BorderStyle.FixedSingle,AccessibleName=L.T("Образец","Preview")};
            Controls.Add(preview);
            UI.Label(this,"HEX",163,65,54,34,10,true);
            Hex=new TextBox{AccessibleName="HEX",Bounds=UI.Box(220,67,248,33),BackColor=UI.Surface,ForeColor=UI.Ink,Font=UI.FontAt(17,true),CharacterCasing=CharacterCasing.Upper};
            Controls.Add(Hex);
            for(int i=0;i<3;i++){
                string name=new[]{"R","G","B"}[i];
                int x=164+104*i;
                UI.Label(this,name,x,103,91,25,10,true);
                var field=Channels[i]=new NumericUpDown{AccessibleName=name,Bounds=UI.Box(x,132,95,34),Maximum=255,BackColor=UI.Surface,ForeColor=UI.Ink,Font=UI.FontAt(15,false)};
                Controls.Add(field);
                field.ValueChanged+=delegate{if(!updating)SelectColor(((int)Channels[0].Value<<16)|((int)Channels[1].Value<<8)|(int)Channels[2].Value,true);};
            }
            int[] palette={0xffffff,0xff4052,0xe0591e,0xffce42,0x29ce86,0x26c4da,0x308bff,0xa557ff,0xff68ba};
            for(int i=0;i<palette.Length;i++){
                int color=palette[i];
                var b=new Button{Bounds=UI.Box(21+51*i,190,43,35),AccessibleName="#"+color.ToString("X6"),BackColor=Color.FromArgb(color|unchecked((int)0xff000000)),FlatStyle=FlatStyle.Flat};
                b.FlatAppearance.BorderColor=UI.Edge;
                b.Click+=delegate{SelectColor(color,true);};Controls.Add(b);
            }
            var other=UI.Button(this,L.T("Расширенный выбор цвета","More color options"),18,236,456,40,"\uE790");
            other.Click+=delegate{
                using(var dialog=new ColorDialog{FullOpen=true,Color=Rgb<0?Color.White:preview.BackColor})
                    if(dialog.ShowDialog(this)==DialogResult.OK)SelectColor(dialog.Color.ToArgb()&0xffffff,true);
            };
            UI.Label(this,L.T("Яркость подсветки","Lighting brightness"),22,283,298,28,10,true);
            percent=UI.Label(this,"",339,283,129,28,10,true);percent.TextAlign=ContentAlignment.MiddleRight;
            Level=new TrackBar{Maximum=100,Value=brightness,AutoSize=false,Bounds=UI.Box(16,317,459,35),TickStyle=TickStyle.None,
                AccessibleName=L.T("Яркость, %","Brightness, %")};
            Controls.Add(Level);Level.ValueChanged+=delegate{percent.Text=Level.Value+"%";};
            description=UI.Label(this,"",22,359,448,53,10,false);
            var cancel=UI.Button(this,L.T("Отмена","Cancel"),163,426,132,41);
            cancel.DialogResult=DialogResult.Cancel;CancelButton=cancel;
            SaveButton=UI.Button(this,L.T("Сохранить","Save"),302,426,172,41);
            SaveButton.DialogResult=DialogResult.OK;AcceptButton=SaveButton;
            Automatic.Click+=delegate{SelectColor(-1,true);};
            Hex.TextChanged+=delegate{
                if(updating)return;
                int value;
                if(ParseHex(Hex.Text,out value)){SelectColor(value,false);return;}
                description.Text=L.T("Введите шесть символов HEX, например #E0591E.","Enter six hexadecimal digits, e.g. #E0591E.");
                description.ForeColor=UI.Error;SaveButton.Enabled=false;
            };
            Hex.Leave+=delegate {if(SaveButton.Enabled && !FollowDevice)SelectColor(Rgb,true);};
            SelectColor(rgb,true);
        }
    }
}
