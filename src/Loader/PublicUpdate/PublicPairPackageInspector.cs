using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace WFAS.HotUpdate
{
    // Diagnostics only. Fixed package schemas for PBCord and Calculations.
    // No candidate assembly is loaded; no script is executed or extracted.
    public static class PublicPairPackageInspector
    {
        const long MaxDll = 64L*1024*1024;
        const long MaxExpanded = 256L*1024*1024;
        const string Manifest = "SHA256SUMS.txt";

        public static void Validate(VerifiedPackageSnapshot snapshot, PublicProduct product,
            string year, string inspectionRoot)
        {
            if (snapshot==null || snapshot.Product!=product || snapshot.RevitYear!=year)
                throw new InvalidDataException("Wrong snapshot product or year.");
            using (var input=snapshot.OpenRead())
                ValidateArchive(input,product,year,snapshot.Version,inspectionRoot);
        }

        // Also used by offline archive fixtures. This method validates content
        // and metadata, not publisher trust. The caller must verify the snapshot.
        public static void ValidateArchive(Stream input, PublicProduct product, string year,
            Version version, string inspectionRoot)
        {
            bool pb=product==PublicProduct.PBCord;
            if ((!pb && product!=PublicProduct.Calculations) ||
                (year!="2024" && year!="2025" && year!="2026" && year!="2027") ||
                version==null || version.Build<0 || version.Revision>0)
                throw new InvalidDataException("Unsupported package identity.");
            var expectedVersion=new Version(version.Major,version.Minor,version.Build,0);
            string folder=pb?"PBCord":"WFAS_Calculations";
            string core=folder+"/"+(pb?"PBCord":"WFAS.Calculations.Core")+".dll";
            string loader=folder+"/"+(pb?"PBCord.Loader":"WFAS.Calculations.Loader")+".dll";
            string addin=folder+".addin";
            var required=new HashSet<string>(new[]{core,loader,addin},StringComparer.Ordinal);
            if (!pb) { required.Add("INSTALL.bat"); required.Add("revit_version.txt"); }
            string root=Path.GetFullPath(inspectionRoot);
            OrdinaryAncestors(root); Directory.CreateDirectory(root); OrdinaryAncestors(root);
            string work=Path.Combine(root,"inspect_"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            try
            {
                OrdinaryAncestors(work);
                using (var zip=new ZipArchive(input,ZipArchiveMode.Read,true))
                {
                    var worker=MetadataWorkerPackage.VerifyArchive(zip,pb?"PBCord":"WFAS_Calculations",year,MetadataWorkerPackage.Approved(pb?"PBCord":"WFAS_Calculations",year));
                    required.UnionWith(worker);
                    if (zip.Entries.Count>required.Count+3) throw new InvalidDataException("Too many archive entries.");
                    var entries=new Dictionary<string,ZipArchiveEntry>(StringComparer.Ordinal);
                    bool directorySeen=false;
                    long expanded=0;
                    foreach (var e in zip.Entries)
                    {
                        string name=e.FullName.Replace('\\','/');
                        if (name==folder+"/" && e.Length==0 && !directorySeen) { directorySeen=true; continue; }
                        if (MetadataWorkerPackage.IsDirectoryEntry(name,pb?"PBCord":"WFAS_Calculations") && e.Length==0) continue;
                        if ((!required.Contains(name) && name!=Manifest) || entries.ContainsKey(name))
                            throw new InvalidDataException("Unexpected or duplicate archive entry.");
                        long limit=(name==core || name==loader || worker.Contains(name,StringComparer.Ordinal))?MaxDll:name=="INSTALL.bat"?1024*1024:16384;
                        if (e.Length<=0 || e.Length>limit || e.Length>MaxExpanded-expanded)
                            throw new InvalidDataException("Archive entry size exceeds limit.");
                        expanded+=e.Length;
                        entries.Add(name,e);
                    }
                    if (entries.Count!=required.Count+1 || !entries.ContainsKey(Manifest) || required.Any(x=>!entries.ContainsKey(x)))
                        throw new InvalidDataException("Incomplete package.");
                    var hashes=new Dictionary<string,string>(StringComparer.Ordinal);
                    string manifest=ReadText(entries[Manifest]);
                    using (var lines=new StringReader(manifest))
                    {
                        string line;
                        while ((line=lines.ReadLine())!=null)
                        {
                            if (line.Length==0) continue;
                            var parts=line.Split('|');
                            if (parts.Length!=2 || !Regex.IsMatch(parts[0],@"\A[0-9a-fA-F]{64}\z"))
                                throw new InvalidDataException("Invalid checksum row.");
                            string name=parts[1].Replace('\\','/');
                            if (!required.Contains(name) || hashes.ContainsKey(name))
                                throw new InvalidDataException("Unexpected or duplicate checksum row.");
                            hashes.Add(name,parts[0]);
                        }
                    }
                    if (hashes.Count!=required.Count) throw new InvalidDataException("Incomplete checksum manifest.");

                    // Only DLLs are written, using fixed names rather than ZIP paths.
                    // Other entries are read in bounded memory and never executed.
                    foreach (string name in required)
                    {
                        var e=entries[name];
                        if (name==core || name==loader)
                        {
                            string file=Path.Combine(work,Path.GetFileName(name));
                            using (var output=new FileStream(file,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
                            {
                                CopyExact(e,output);
                                output.Position=0;
                                CheckHash(output,hashes[name]);
                            }
                        }
                        else
                        {
                            using (var data=new MemoryStream())
                            {
                                CopyExact(e,data); data.Position=0; CheckHash(data,hashes[name]);
                                data.Position=0;
                                if (name==addin) VerifyAddin(data,loader,pb);
                                if (name=="revit_version.txt" && Decode(data.ToArray()).Trim()!=year)
                                    throw new InvalidDataException("Wrong Revit year marker.");
                            }
                        }
                    }
                    string productName=(pb?"PBCord":"WFAS Calculations")+" Revit "+year;
                    CheckAssembly(Path.Combine(work,Path.GetFileName(core)),expectedVersion,productName,false);
                    CheckAssembly(Path.Combine(work,Path.GetFileName(loader)),expectedVersion,productName,pb);
                }
            }
            finally
            {
                // Best effort cleanup of this operation's temporary files only.
                try { OrdinaryAncestors(work); Directory.Delete(work,true); } catch { }
            }
        }

        static void OrdinaryAncestors(string path)
        {
            for (string p=Path.GetFullPath(path); !string.IsNullOrEmpty(p); p=Path.GetDirectoryName(p))
                if ((Directory.Exists(p)||File.Exists(p)) && (File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)
                    throw new InvalidDataException("Reparse point in inspection path.");
        }

        static void CopyExact(ZipArchiveEntry entry,Stream output)
        {
            using (var source=entry.Open())
            {
                byte[] buffer=new byte[81920]; long total=0; int n;
                while ((n=source.Read(buffer,0,buffer.Length))>0)
                {
                    if (n>entry.Length-total) throw new InvalidDataException("Expanded entry exceeds declared length.");
                    output.Write(buffer,0,n); total+=n;
                }
                if (total!=entry.Length) throw new InvalidDataException("Truncated archive entry.");
            }
        }

        static string Decode(byte[] bytes)
        {
            try { return new UTF8Encoding(false,true).GetString(bytes).TrimStart('\uFEFF'); }
            catch (DecoderFallbackException ex) { throw new InvalidDataException("Invalid text encoding.",ex); }
        }
        static string ReadText(ZipArchiveEntry entry)
        {
            using (var data=new MemoryStream()) { CopyExact(entry,data); return Decode(data.ToArray()); }
        }
        static void CheckHash(Stream data,string digest)
        {
            if (!string.Equals(UpdatePolicy.Sha256(data),digest,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Inner checksum mismatch.");
        }

        static void VerifyAddin(Stream data,string loader,bool pb)
        {
            var xml=new XmlDocument{XmlResolver=null};
            var settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16384};
            using (var reader=XmlReader.Create(data,settings))
            {
                try { xml.Load(reader); }
                catch (XmlException ex) { throw new InvalidDataException("Invalid Revit manifest.",ex); }
            }
            var entries=xml.SelectNodes("/RevitAddIns/AddIn");
            if (xml.DocumentElement==null || xml.DocumentElement.Name!="RevitAddIns" ||
                entries.Count!=1 || xml.DocumentElement.ChildNodes.OfType<XmlElement>().Count()!=1 ||
                entries[0].Attributes["Type"]?.Value!="Application")
                throw new InvalidDataException("Invalid Revit manifest.");
            var entry=entries[0];
            string Value(string key)
            {
                var nodes=entry.SelectNodes(key);
                if (nodes.Count!=1) throw new InvalidDataException("Ambiguous Revit manifest.");
                return nodes[0].InnerText;
            }
            if (Value("Assembly").Replace('\\','/')!=loader ||
                !string.Equals(Value("AddInId"),pb?"9e82b65a-57a7-4dc3-8f2b-ff2e84e80b24":"c6af4b19-b21e-4f07-a98c-1e5b8c39e52a",StringComparison.OrdinalIgnoreCase) ||
                Value("FullClassName")!=(pb?"PBCord.Loader.App":"WFAS.Calculations.App"))
                throw new InvalidDataException("Wrong Revit manifest identity.");
        }

        static void CheckAssembly(string file,Version expected,string productName,bool independentLoader)
        {
            try
            {
                var identity=AssemblyName.GetAssemblyName(file);
                var v=identity.Version;
                if (identity.Name!=Path.GetFileNameWithoutExtension(file) || v==null || v.Revision!=0 ||
                    (independentLoader ? (v<=new Version(0,0,0,0) || v>expected) : v!=expected) ||
                    FileVersionInfo.GetVersionInfo(file).ProductName!=productName)
                    throw new InvalidDataException("Wrong assembly identity, version or Revit product metadata.");
            }
            catch (BadImageFormatException ex) { throw new InvalidDataException("Invalid managed assembly.",ex); }
        }
    }
}
