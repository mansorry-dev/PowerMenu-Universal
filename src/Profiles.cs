using System;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using System.Collections.Generic;
using System.Windows.Forms;

namespace PowerMenu {
    public sealed partial class Options {
        public bool AutoEco,Paused,DarkNow,Night,WarnLoad,LeaveScreen,LeaveMute,WarnHeat;
        public int IdleMinutes=30,NightStart=23,NightEnd=7,Position;
        public string Games="FortniteClient-Win64-Shipping",Folders="",Protected="";
        public Guid Prior,PriorProfile,Original;
        public uint IdleStamp;
        public string[] Log=new string[0];
        public Binding[] Quick=new Binding[5];
        public List<CustomProfile> Others=new List<CustomProfile>();
        [XmlIgnore] public bool Automatic {get{return Prior!=Guid.Empty;}}
        [XmlIgnore] public IEnumerable<CustomProfile> Profiles {get{return new[]{Custom}.Concat(Others);}}
        public CustomProfile Find(Guid id){return Profiles.FirstOrDefault(x=>x.Plan==id);}
        public void SelectProfile(CustomProfile p) {
            if(Custom==p)return;
            int index=Others.IndexOf(p);
            if(index<0)throw new InvalidOperationException(L.T("Профиль удалён.","Profile deleted."));
            Others[index]=Custom;Custom=p;
        }
        public void ValidateExtra(){
            if(Theme!="light" && Theme!="dark")Theme="";
            if(Language!="ru" && Language!="en")Language="";
            Monitored=Monitored??"";Protected=Protected??"";
            if(IdleMinutes<1)IdleMinutes=30;
            if(Profiles.Any(p=>p==null || !p.Valid() || p.Plan==Guid.Empty || Plans.Contains(p.Plan) || Power.Templates.Contains(p.Plan))
                || Profiles.Select(x=>x.Plan).Distinct().Count()!=Others.Count+1 ||
                Profiles.Select(x=>x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=Others.Count+1 ||
                NightStart<0 || NightStart>23 || NightEnd<0 || NightEnd>23 || Position<0 || Position>2 ||
                Quick==null || Quick.Length!=5 || Quick.Any(x=>x!=null && (!x.Valid || x.Key==0)))
                throw new InvalidDataException(L.T("Проверьте профили, часы и сочетания клавиш.","Check profiles, hours and shortcuts."));
        }
        public bool Blackout(int hour){
            return DarkNow || (Night && (NightStart<NightEnd ? hour>=NightStart && hour<NightEnd : hour>=NightStart || hour<NightEnd));
        }
        public void Record(string line) {
            Log=new[]{DateTime.Now.ToString("dd.MM HH:mm")+"   "+line}.Concat(Log).Take(100).ToArray();
        }
        public static string LocalFolder {get{return Folder;}}
    }

    sealed partial class Menu {
        static Form Page(string title,int height,int width=474){
            var f=new Form();
            UI.FormStyle(f,title,width,height);
            UI.Label(f,title,20,10,width-40,39,16,true);
            return f;
        }
        static void Back(Form f,int y,int x=325) {
            var back=UI.Button(f,L.T("Назад","Back"),x,y,128,40,"\uE72B");
            back.DialogResult=DialogResult.Cancel;f.CancelButton=back;
        }
        static TextBox Entry(Form f,string name,string text,int x,int y,int width){
            var t=new TextBox{AccessibleName=name,Text=text,Bounds=UI.Box(x,y,width,27),ForeColor=UI.Ink,BackColor=UI.Surface};
            f.Controls.Add(t);return t;
        }
        static CheckBox Toggle(Form f,string name,bool value,int y){
            var b=new CheckBox{Text=name,Checked=value,Bounds=UI.Box(22,y,428,32)};
            f.Controls.Add(b);return b;
        }
        void Profiles(Form owner) {
            using(var f=Page(L.T("Профили","Profiles"),416)){
                var list=new ListBox {Bounds=UI.Box(21,83,431,127),BackColor=UI.Surface,ForeColor=UI.Ink,
                    IntegralHeight=false,Font=UI.FontAt(15,false),HorizontalScrollbar=true};
                list.DrawMode=DrawMode.OwnerDrawFixed;list.ItemHeight=UI.Px(29);
                list.DrawItem+=delegate(object sender,DrawItemEventArgs e){
                    if(e.Index<0)return;
                    bool chosen=(e.State&DrawItemState.Selected)!=0;
                    using(var brush=new System.Drawing.SolidBrush(chosen?UI.Selected:UI.Surface))e.Graphics.FillRectangle(brush,e.Bounds);
                    TextRenderer.DrawText(e.Graphics,list.Items[e.Index].ToString(),list.Font,e.Bounds,chosen?UI.Accent:UI.Ink,
                        TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
                    if(list.Focused)e.DrawFocusRectangle();
                };
                f.Controls.Add(list);
                var hint=UI.Label(f,"",22,51,430,27,10,true);
                var apply=UI.Button(f,L.T("Включить","Activate"),18,216,145,41,"\uE768");
                var edit=UI.Button(f,L.T("Параметры","Edit"),165,216,142,41);
                var create=UI.Button(f,L.T("Создать","Create"),309,216,146,41,"\uE710");
                var rename=UI.Button(f,L.T("Переименовать","Rename"),18,261,218,40);
                var remove=UI.Button(f,L.T("Удалить","Delete"),238,261,217,40);
                UI.Label(f,L.T("«Создать» копирует выделенный профиль. Подсветка и охлаждение настраиваются отдельно.","Create copies the highlighted profile. Use Lighting and Cooling to manage the selected profile."),22,306,430,47,9,false).ForeColor=UI.Muted;
                Back(f,360);
                CustomProfile[] items=null;
                Func<CustomProfile> pick=()=>items[Math.Max(0,list.SelectedIndex)];
                Action<Guid> refresh=id=>{
                    items=config.Profiles.OrderBy(x=>x.Name).ToArray();
                    var live=Power.Active();
                    hint.Text=L.T("В главном меню  ·  ","In main menu  ·  ")+config.Custom.Name;
                    list.Items.Clear();
                    foreach(var p in items)list.Items.Add((p.Plan==live?"✓  ":"    ")+p.Name+(p.Plan==live?L.T("   ·   активен","   ·   active"):""));
                    list.SelectedIndex=Math.Max(0,Array.FindIndex(items,x=>x.Plan==id));
                };
                refresh(config.Custom.Plan);
                apply.Click+=delegate {
                    var p=pick();var old=config.Custom;config.SelectProfile(p);
                    if(!Apply(3)){config.SelectProfile(old);Persist();}
                    refresh(config.Custom.Plan);
                };
                list.DoubleClick+=delegate {apply.PerformClick();};
                edit.Click+=delegate {
                    var p=pick();
                    using(var dlg=new ProfileEditor(p,config.SyncGccFans)){
                        if(dlg.ShowDialog(f)!=DialogResult.OK)return;
                        int index=config.Others.IndexOf(p);
                        if(index<0)config.Custom=dlg.Result;else config.Others[index]=dlg.Result;
                        SaveSection(f,delegate{if(index<0)config.Custom=p;else config.Others[index]=p;},m=>index<0 && m==3);
                        refresh(p.Plan);
                    }
                };
                Action<bool> name=add=>{
                    var p=pick();
                    using(var dialog=Page(add?L.T("Новый профиль","New profile"):L.T("Название профиля","Profile name"),182,440)){
                        var input=Entry(dialog,L.T("Название","Name"),add?"":p.Name,22,55,394);input.MaxLength=24;
                        UI.Label(dialog,L.T("До 24 символов. Название должно быть уникальным.","Use a unique name up to 24 characters."),22,82,395,26,9,false);
                        SettingsHub.Actions(dialog,123);
                        dialog.FormClosing+=delegate(object s,FormClosingEventArgs e){
                            string v=input.Text.Trim();
                            if(dialog.DialogResult==DialogResult.OK && (v.Length==0 || v.Any(Char.IsControl) || config.Profiles.Any(x=>(add || x!=p) && x.Name.Equals(v,StringComparison.OrdinalIgnoreCase)))){
                                MessageBox.Show(dialog,L.T("Введите другое название.","Choose a different name."));e.Cancel=true;
                            }
                        };
                        if(dialog.ShowDialog(f)!=DialogResult.OK)return;
                        if(add){p=p.Copy();p.Plan=Guid.NewGuid();config.Others.Add(p);}
                        string before=p.Name;p.Name=input.Text.Trim();
                        if(!Persist()){if(add)config.Others.Remove(p);else p.Name=before;}
                        refresh(p.Plan);
                    }
                };
                create.Click+=delegate {name(true);};rename.Click+=delegate {name(false);};
                remove.Click+=delegate {
                    var p=pick();
                    if(p.Plan==Power.Active()){MessageBox.Show(f,L.T("Сначала включите другой режим.","Activate a different mode first."));return;}
                    if(MessageBox.Show(f,L.T("Удалить профиль «","Delete profile «")+p.Name+"»?"+(config.Others.Count==0?L.T(" Будет создан стандартный профиль."," A default profile will be created."):""),L.T("Удаление","Delete profile"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                    var old=config.Custom;var others=config.Others.ToList();
                    if(p==old){
                        if(config.Others.Count==0)config.Custom=new CustomProfile();
                        else config.SelectProfile(config.Others[0]);
                    }
                    config.Others.Remove(p);
                    if(!Persist()){config.Custom=old;config.Others=others;}
                    refresh(config.Custom.Plan);
                };
                f.ShowDialog(owner);
            }
        }
        bool Persist(){
            try {config.Save();return true;}
            catch(Exception e){Feedback(L.T("Ошибка сохранения · ","Could not save · ")+e.Message,true);tray.ShowBalloonTip(6000,"PowerMenu",e.Message,ToolTipIcon.Warning);return false;}
        }
    }
}
