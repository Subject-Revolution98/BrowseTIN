using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace BrowseTIN
{
    internal static class ExtensionStore
    {
        const int MaxFiles=10000, MaxDepth=32;
        const long MaxBytes=256L*1024*1024;
        // Never install from a profile folder which Chrome or Edge can modify.
        internal static string Snapshot(string source,string profile)
        {
            source=Path.GetFullPath(source);
            string store=Path.GetFullPath(Path.Combine(profile,"ExtensionFiles"));
            if (Under(store,source) || Under(source,store))
                throw new InvalidDataException("Select an extension outside BrowseTIN storage.");
            CheckPlain(source);
            ExtensionManifest.Read(source);
            Directory.CreateDirectory(store);
            CheckPlain(store);
            string stage=Path.Combine(store,"staging-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try
            {
                int files=0; long bytes=0; var inventory=new List<string>();
                Copy(source,stage,"",0,ref files,ref bytes,inventory);
                ExtensionManifest.Read(stage);
                string hash;
                using(var sha=SHA256.Create())
                    hash=Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(String.Join("\n",inventory.OrderBy(v=>v,StringComparer.Ordinal)))));
                string target=Path.Combine(store,hash);
                if (Directory.Exists(target))
                {
                    CheckPlain(target);
                    var existing=new List<string>(); int count=0; long size=0;
                    Copy(target,null,"",0,ref count,ref size,existing);
                    if (!inventory.OrderBy(v=>v,StringComparer.Ordinal).SequenceEqual(existing.OrderBy(v=>v,StringComparer.Ordinal)))
                        throw new IOException("Existing extension snapshot differs.");
                    return target;
                }
                Directory.Move(stage,target);
                return target;
            }
            finally { if(Directory.Exists(stage)) Directory.Delete(stage,true); }
        }
        static bool Under(string p,string parent)
        {
            string root=parent.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            return p.Equals(root,StringComparison.OrdinalIgnoreCase) ||
                p.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
        }
        static void CheckPlain(string path)
        {
            if ((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("Linked extension files are not supported.");
        }
        static string Hex(byte[] bytes) { return BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant(); }
        static void Copy(string source,string dest,string rel,int depth,ref int files,ref long bytes,List<string> inventory)
        {
            if(depth>MaxDepth) throw new InvalidDataException("Extension directory is too deep.");
            CheckPlain(source);
            if(dest!=null) Directory.CreateDirectory(dest);
            foreach(string path in Directory.EnumerateFiles(source))
            {
                CheckPlain(path);
                if(++files>MaxFiles) throw new InvalidDataException("Extension contains too many files.");
                string name=Path.GetFileName(path);
                using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
                {
                    bytes+=input.Length;
                    if(bytes>MaxBytes) throw new InvalidDataException("Extension is larger than 256 MiB.");
                    string hash;
                    using(var sha=SHA256.Create()) hash=Hex(sha.ComputeHash(input));
                    inventory.Add(rel+name+"\t"+input.Length+"\t"+hash);
                    if(dest!=null)
                    {
                        input.Position=0;
                        using(var output=new FileStream(Path.Combine(dest,name),FileMode.CreateNew,FileAccess.Write,FileShare.None))
                            input.CopyTo(output);
                    }
                }
            }
            foreach(string sub in Directory.EnumerateDirectories(source))
            {
                string name=Path.GetFileName(sub);
                // Chrome adds verification metadata to installed version folders.
                // It is not unpacked extension content and WebView2 can reject it.
                if(depth==0 && name.Equals("_metadata",StringComparison.OrdinalIgnoreCase)) continue;
                Copy(sub,dest==null?null:Path.Combine(dest,name),rel+name+"/",depth+1,ref files,ref bytes,inventory);
            }
        }
    }
}
