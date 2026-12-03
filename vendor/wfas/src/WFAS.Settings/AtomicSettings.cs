using System;
using System.IO;
using System.Text;
namespace WFAS.Settings
{
    // Cooperative exclusive writer lock; serialization and schema migration belong to the product.
    public sealed class AtomicSettings
    {
        private readonly string path;
        public AtomicSettings(string product,string file)
        {
            Validate(product); Validate(file);
            path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WFAS",product,file);
        }
        private AtomicSettings(string existingPath)
        {
            path=Path.GetFullPath(existingPath);
        }
        // Explicit opt-in for existing product settings; preserves rollback compatibility.
        public static AtomicSettings ForExistingPath(string existingPath)=>new AtomicSettings(existingPath);
        public string ReadBackup()=>File.Exists(path+".bak")?File.ReadAllText(path+".bak",Encoding.UTF8):null;
        public string ReadValidated(Func<string,bool> valid)
        {
            if(valid==null)throw new ArgumentNullException(nameof(valid));
            string primary=null;
            try{primary=Read();}catch(IOException){}catch(UnauthorizedAccessException){}
            if(primary!=null&&valid(primary))return primary;
            var backup=ReadBackup();
            if(backup!=null&&valid(backup))return backup;
            if(primary==null&&backup==null&&!File.Exists(path))return null;
            throw new InvalidDataException("No valid settings copy.");
        }
        private void PruneCorruptCopies()
        {
            try
            {
                var files=new DirectoryInfo(Path.GetDirectoryName(path)).GetFiles(Path.GetFileName(path)+".corrupt.*");
                Array.Sort(files,(a,b)=>b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
                for(int i=3;i<files.Length;i++)files[i].Delete();
            }
            catch(IOException){}catch(UnauthorizedAccessException){}
        }
        private static void Validate(string value)
        {
            if(string.IsNullOrWhiteSpace(value)||value=="."||value==".."||value.EndsWith(".")||value.EndsWith(" ")||value.IndexOfAny(Path.GetInvalidFileNameChars())>=0||value.Contains("/")||value.Contains("\\")||value.Contains(":")) throw new ArgumentException("Invalid path segment.");
        }
        public string Read() => File.Exists(path)?File.ReadAllText(path,Encoding.UTF8):null;
        public void Write(string content)=>Write(content,null);
        public void Write(string content,Func<string,bool> valid)
        {
            if(valid!=null&&!valid(content))throw new InvalidDataException("Invalid settings content.");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            // Keep the lock file: deleting it would allow a second writer to lock a different inode.
            using(var writer=new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
                WriteLocked(content,valid);
        }
        public void WriteIfUnchanged(string content,Func<string,bool> valid,string expected)
        {
            if(valid==null)throw new ArgumentNullException(nameof(valid));
            if(!valid(content))throw new InvalidDataException("Invalid settings content.");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using(var writer=new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
            {
                if(!string.Equals(ReadValidated(valid),expected,StringComparison.Ordinal))
                    throw new IOException("Settings changed since loading.");
                WriteLocked(content,valid);
            }
        }
        private void WriteLocked(string content,Func<string,bool> valid)
        {
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    var bytes=new UTF8Encoding(false).GetBytes(content);
                    stream.Write(bytes,0,bytes.Length);
                    stream.Flush(true);
                }
                if(File.Exists(path))
                {
                    // Never rotate an invalid primary over a potentially valid backup.
                    var backup=valid!=null&&!valid(Read())?path+".corrupt."+Guid.NewGuid().ToString("N"):path+".bak";
                    File.Replace(temp,path,backup);
                    PruneCorruptCopies();
                }
                else File.Move(temp,path);
            }
            finally { try{if(File.Exists(temp)) File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){} }
        }
    }
}
