using System;
using System.IO;
using System.Net;
using System.Diagnostics;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PowerMenu {
    static class Releases {
        internal const string Repository="mansorry-dev/PowerMenu-Universal";
        public static bool Valid(string repo) {
            return repo!=null && Regex.IsMatch(repo,@"\A[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9_][A-Za-z0-9._-]{0,99}\z");
        }
        [DataContract] sealed class Release {
            [DataMember] public string tag_name {get;set;}
            [DataMember] public bool prerelease {get;set;}
            [DataMember] public bool draft {get;set;}
        }
        public static Version Parse(Stream data) {
            var item=(Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(data);
            if(item==null || item.draft || item.prerelease || !Regex.IsMatch(item.tag_name??"",@"\A[vV]?\d{1,5}(\.\d{1,5}){0,3}\z"))
                throw new InvalidDataException(L.T("Неподходящий формат версии.","Unsupported release tag."));
            string[] parts=item.tag_name.TrimStart('v','V').Split('.');
            return new Version(int.Parse(parts[0]),parts.Length>1?int.Parse(parts[1]):0,
                parts.Length>2?int.Parse(parts[2]):0,parts.Length>3?int.Parse(parts[3]):0);
        }
        public static Version Latest(){
            if(!Valid(Repository))throw new InvalidOperationException();
            var req=(HttpWebRequest)WebRequest.Create("https://api.github.com/repos/"+Repository+"/releases/latest");
            req.UserAgent="PowerMenu-Universal/7.1";req.Accept="application/vnd.github+json";
            req.AllowAutoRedirect=false;req.Timeout=req.ReadWriteTimeout=8000;
            using(var response=(HttpWebResponse)req.GetResponse())
            using(var stream=response.GetResponseStream())
            using(var data=new MemoryStream()){
                if(response.StatusCode!=HttpStatusCode.OK)throw new IOException();
                var buffer=new byte[8192];int size;
                while((size=stream.Read(buffer,0,buffer.Length))>0){
                    if(data.Length+size>1048576)throw new InvalidDataException();
                    data.Write(buffer,0,size);
                }
                data.Position=0;return Parse(data);
            }
        }
    }
    sealed partial class Menu {
        internal void About(Form owner) {
            using(var f=Page("PowerMenu Universal v7.1",511,490)){
                UI.Label(f,"Language  ·  Язык",22,59,444,28,11,true);
                string[] languages={"","ru","en"};
                var buttons=new PeriodButton[3];
                Action localize=null;
                var note=UI.Label(f,"",22,145,445,43,9.5f,false);
                for(int i=0;i<3;i++){
                    int index=i;
                    var item=buttons[i]=new PeriodButton(""){
                        Bounds=UI.Box(18+i*151,94,149,43),Active=config.Language==languages[i]};
                    item.Click+=delegate{
                        var old=config.Language;config.Language=languages[index];
                        if(!Persist()){config.Language=old;return;}
                        ChangeLanguage();
                        var hub=owner as SettingsHub;
                        if(hub!=null)hub.RefreshLanguage();
                        localize();
                    };f.Controls.Add(item);
                }
                var themeLabel=UI.Label(f,"",22,190,440,28,11,true);
                string[] themes={"","light","dark"};
                var themeButtons=new PeriodButton[3];
                for(int i=0;i<3;i++){
                    int index=i;
                    var b=themeButtons[i]=new PeriodButton(""){
                        Bounds=UI.Box(18+i*151,224,149,43),Active=config.Theme==themes[i]};
                    b.Click+=delegate{
                        var old=config.Theme;config.Theme=themes[index];
                        if(!Persist()){config.Theme=old;return;}
                        var muted=UI.Muted;var error=UI.Error;
                        UpdateTheme();
                        if(owner!=this)UI.RefreshPage(owner,muted,error);
                        UI.RefreshPage(f,muted,error);
                        for(int j=0;j<3;j++)themeButtons[j].Active=j==index;
                    };
                    f.Controls.Add(b);
                }
                var updates=UI.Label(f,"",22,283,440,28,11,true);
                UI.Label(f,"© 2026 mansorry-dev  ·  GPL-3.0-only",22,453,301,36,9,false);
                bool ready=Releases.Valid(Releases.Repository);
                var state=UI.Label(f,"",22,314,440,62,10,false);
                var check=UI.Button(f,"",18,384,219,43);
                var open=UI.Button(f,"",241,384,222,43);
                Back(f,451,335);
                check.Enabled=open.Enabled=ready;
                Func<string> message=()=>ready?L.T("Проверка вручную через GitHub. Установка только по вашему выбору.","Checks GitHub on demand. No automatic installation."):
                    L.T("Репозиторий не задан. Проверка обновлений отключена.","No repository configured. Update checks are disabled.");
                localize=delegate{
                    string[] names={L.T("Системный","System"),"Русский","English"};
                    string[] colors={L.T("Как в Windows","Windows"),L.T("Светлая","Light"),L.T("Тёмная","Dark")};
                    for(int i=0;i<3;i++){
                        buttons[i].Text=names[i];buttons[i].Active=config.Language==languages[i];
                        themeButtons[i].Text=colors[i];themeButtons[i].Active=config.Theme==themes[i];
                    }
                    note.Text=L.T("Язык и тема применяются сразу.","Language and theme changes apply immediately.");
                    themeLabel.Text=L.T("Тема приложения","App theme");
                    updates.Text=L.T("Обновления","Updates");
                    state.Text=message();
                    check.Text=L.T("Проверить версию","Check for updates");
                    open.Text=L.T("Открыть выпуски","Open releases");
                    ((Control)f.CancelButton).Text=L.T("Назад","Back");
                    f.Invalidate(true);
                };
                localize();
                check.Click+=async delegate{
                    check.Enabled=false;message=()=>L.T("Проверяем…","Checking…");state.Text=message();
                    try{
                        var v=await Task.Run(()=>Releases.Latest());
                        message=()=>v>typeof(Menu).Assembly.GetName().Version?
                            L.T("Доступна версия ","New version available ")+v:L.T("У вас актуальная версия.","Up to date.");
                    }catch{message=()=>L.T("Не удалось проверить выпуск. Повторите позже.","Could not check the release. Try again later.");}
                    finally{if(!f.IsDisposed){check.Enabled=true;state.Text=message();}}
                };
                open.Click+=delegate{
                    if(!ready)return;
                    try{Process.Start(new ProcessStartInfo("https://github.com/"+Releases.Repository+"/releases"){UseShellExecute=true});}
                    catch(Exception ex){MessageBox.Show(f,ex.Message);}
                };
                f.ShowDialog(owner);
            }
        }
    }
}
