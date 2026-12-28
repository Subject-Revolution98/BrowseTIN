using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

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
        public static ExtensionManifest Read(string folder)
        {
            string path=Path.Combine(folder,"manifest.json");
            if(!File.Exists(path)) throw new FileNotFoundException("manifest.json",path);
            if(new FileInfo(path).Length>1024*1024) throw new InvalidDataException("Manifest > 1 MiB");
            var data=Preferences.Serializer().DeserializeObject(File.ReadAllText(path)) as Dictionary<string,object>;
            if(data==null) throw new InvalidDataException("manifest.json");
            int mv;
            string name=Clean(Field(data,"name") as string);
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
            return new ExtensionManifest { Name=name, Version=version, ManifestVersion=mv, Permissions=perms.ToArray() };
        }
    }
}
