using System;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace BrowseTIN
{
    // Import a locally selected ZIP containing an unpacked extension. No CRX
    // rewriting, executables, or store restrictions are bypassed.
    internal sealed class ExtensionArchive : IDisposable
    {
        readonly string stage;
        internal string Folder { get; private set; }
        ExtensionArchive(string root) { stage=root; }

        internal static ExtensionArchive Open(string archive,string profile)
        {
            var input=new FileInfo(archive);
            if(input.Length>256L*1024*1024) throw new InvalidDataException("ZIP exceeds 256 MiB.");
            string parent=Path.Combine(profile,"ExtensionImports");
            Directory.CreateDirectory(parent);
            if((File.GetAttributes(parent)&FileAttributes.ReparsePoint)!=0) throw new InvalidDataException("Linked staging directory.");
            var result=new ExtensionArchive(Path.Combine(parent,"zip-"+Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(result.stage);
            try
            {
                using(var stream=File.OpenRead(archive))
                using(var zip=new ZipArchive(stream,ZipArchiveMode.Read,false))
                {
                    int count=0; long bytes=0;
                    foreach(var entry in zip.Entries)
                    {
                        if(++count>10000) throw new InvalidDataException("Too many ZIP entries.");
                        string name=entry.FullName.Replace('\\','/');
                        bool directory=name.EndsWith("/",StringComparison.Ordinal);
                        var parts=name.TrimEnd('/').Split('/');
                        if(parts.Length>32 || parts.Any(p=>p.Length==0 || p=="." || p==".." ||
                            p.EndsWith(" ",StringComparison.Ordinal) || p.EndsWith(".",StringComparison.Ordinal) ||
                            p.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || p.Contains(":") || DeviceName(p)))
                            throw new InvalidDataException("Unsafe ZIP path.");
                        if(((entry.ExternalAttributes>>16)&0xf000)==0xa000 || (entry.ExternalAttributes&0x400)!=0)
                            throw new InvalidDataException("ZIP links are not allowed.");
                        string target=Path.GetFullPath(Path.Combine(result.stage,String.Join(Path.DirectorySeparatorChar.ToString(),parts)));
                        if(!target.StartsWith(result.stage+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("Unsafe ZIP path.");
                        if(directory) { Directory.CreateDirectory(target); continue; }
                        bytes+=entry.Length;
                        if(bytes>256L*1024*1024) throw new InvalidDataException("Extracted ZIP exceeds 256 MiB.");
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        using(var source=entry.Open())
                        using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                        {
                            var buffer=new byte[65536]; long actual=0; int n;
                            while((n=source.Read(buffer,0,buffer.Length))>0)
                            {
                                actual+=n;
                                if(actual>entry.Length) throw new InvalidDataException("ZIP entry exceeds its declared size.");
                                output.Write(buffer,0,n);
                            }
                            if(actual!=entry.Length) throw new InvalidDataException("ZIP entry has an invalid size.");
                        }
                    }
                }
                if(File.Exists(Path.Combine(result.stage,"manifest.json"))) result.Folder=result.stage;
                else
                {
                    var choices=Directory.GetDirectories(result.stage).Where(d=>File.Exists(Path.Combine(d,"manifest.json"))).ToArray();
                    if(choices.Length!=1) throw new InvalidDataException("Expected one unpacked extension with manifest.json.");
                    result.Folder=choices[0];
                }
                ExtensionManifest.Read(result.Folder);
                return result;
            }
            catch { result.Dispose(); throw; }
        }

        static bool DeviceName(string name)
        {
            string stem=name.Split('.')[0].ToUpperInvariant();
            return stem=="CON" || stem=="PRN" || stem=="AUX" || stem=="NUL" ||
                System.Text.RegularExpressions.Regex.IsMatch(stem,@"\A(?:COM|LPT)[1-9¹²³]\z");
        }

        public void Dispose()
        {
            try { if(Directory.Exists(stage)) Directory.Delete(stage,true); }
            catch(IOException) { }
            catch(UnauthorizedAccessException) { }
        }
    }
}
