using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace BrowseTIN
{
    // Preview only; never executes extension scripts or extracts an unverified CRX/XPI.
    internal sealed class ExtensionManifest
    {
        public string Name, Version;
        public int ManifestVersion;
        public string[] Permissions;
        static object Field(Dictionary<string,object> data,string key)
        {
            object value; return data.TryGetValue(key,out value)?value:null;
        }
        static string Clean(string value)
        {
            return new string((value??"").Where(c=>!Char.IsControl(c) &&
                Char.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.Format).Take(160).ToArray()).Trim();
        }
        static string LocalName(string folder,Dictionary<string,object> data,string name)
        {
            if(String.IsNullOrEmpty(name) || !name.StartsWith("__MSG_",StringComparison.OrdinalIgnoreCase) ||
                !name.EndsWith("__",StringComparison.Ordinal)) return name;
            string locale=Field(data,"default_locale") as string;
            if(String.IsNullOrEmpty(locale) || !Regex.IsMatch(locale,@"\A[A-Za-z0-9_-]{1,32}\z")) return name;
            try
            {
                string path=Path.Combine(folder,"_locales",locale,"messages.json");
                if(!File.Exists(path) || new FileInfo(path).Length>1024*1024) return name;
                var messages=Preferences.Serializer().DeserializeObject(File.ReadAllText(path)) as Dictionary<string,object>;
                if(messages==null) return name;
                string key=name.Substring(6,name.Length-8);
                var entry=messages.FirstOrDefault(x=>x.Key.Equals(key,StringComparison.OrdinalIgnoreCase)).Value as Dictionary<string,object>;
                return entry==null ? name : (Field(entry,"message") as string ?? name);
            }
            catch(Exception) { return name; }
        }

        public static ExtensionManifest Read(string folder)
        {
            string path=Path.Combine(folder,"manifest.json");
            if(!File.Exists(path)) throw new FileNotFoundException("manifest.json",path);
            if(new FileInfo(path).Length>1024*1024) throw new InvalidDataException("Manifest > 1 MiB");
            var data=Preferences.Serializer().DeserializeObject(File.ReadAllText(path)) as Dictionary<string,object>;
            if(data==null) throw new InvalidDataException("manifest.json");
            int mv;
            string name=Clean(LocalName(folder,data,Field(data,"name") as string));
            string version=Clean(Field(data,"version") as string);
            if(name.Length==0 || version.Length==0 || !Int32.TryParse(Convert.ToString(Field(data,"manifest_version")),out mv) ||
                (mv!=2 && mv!=3)) throw new InvalidDataException("name, version, manifest_version (2/3)");
            var perms=new List<string>();
            foreach(string key in new[]{"permissions","host_permissions","optional_permissions","optional_host_permissions"})
            {
                var values=Field(data,key) as object[];
                if(values==null) continue;
                foreach(var item in values.OfType<string>())
                {
                    string clean=Clean(item);
                    if(clean.Length>0 && !perms.Contains(clean)) perms.Add(clean);
                }
            }
            var scripts=Field(data,"content_scripts") as object[];
            if(scripts!=null)
                foreach(var script in scripts.OfType<Dictionary<string,object>>())
                {
                    var matches=Field(script,"matches") as object[];
                    if(matches!=null) foreach(var match in matches.OfType<string>())
                    {
                        string clean=Clean(match);
                        if(clean.Length>0 && !perms.Contains(clean)) perms.Add(clean);
                    }
                }
            return new ExtensionManifest { Name=name, Version=version, ManifestVersion=mv, Permissions=perms.ToArray() };
        }
    }
}
