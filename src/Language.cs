using System;
using System.IO;
using System.Globalization;
using System.Xml;

namespace PowerMenu {
    static class L {
        static readonly bool RussianWindows=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ru";
        internal static volatile bool English=!RussianWindows;
        internal static void Select(string id){
            English=id=="en" || id!="ru" && !RussianWindows;
        }
        internal static string T(string ru,string en){return English?en:ru;}
        internal static void Initialize(string folder){
            string path=Path.Combine(folder,"settings.xml");
            if(!File.Exists(path))return;
            using(var xml=XmlReader.Create(path,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null})){
                if(xml.ReadToFollowing("Language")){
                    Select(xml.ReadElementContentAsString());
                }
            }
        }
    }
}
