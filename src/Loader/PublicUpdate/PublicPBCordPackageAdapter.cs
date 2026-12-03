using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using WFAS.HotUpdate;

namespace PBCord.Loader
{
    // Diagnostic candidate only; no queue writer, no installation or activation.
    internal static class PublicPBCordPackageAdapter
    {
        internal static PublicUpdateRoute InspectSignedPackage(string zipPath, PublicRelease release,
            string year, ReleaseChannel selectedChannel, string approvedCommit, RSAParameters trustedPublicKey,
            ReleaseChannel installedChannel, bool revitOpen)
        {
            PublicCompatibilityReport ignored;
            return InspectSignedPackage(zipPath,release,year,selectedChannel,approvedCommit,trustedPublicKey,installedChannel,revitOpen,out ignored);
        }

        internal static PublicUpdateRoute InspectSignedPackage(string zipPath, PublicRelease release,
            string year, ReleaseChannel selectedChannel, string approvedCommit, RSAParameters trustedPublicKey,
            ReleaseChannel installedChannel, bool revitOpen, out PublicCompatibilityReport evidence)
        {
            return PrepareSignedPackage(zipPath,release,year,selectedChannel,approvedCommit,trustedPublicKey,installedChannel,revitOpen,out evidence).Route;
        }

        internal static PreparedPublicUpdate PrepareSignedPackage(string zipPath, PublicRelease release,
            string year, ReleaseChannel selectedChannel, string approvedCommit, RSAParameters trustedPublicKey,
            ReleaseChannel installedChannel, bool revitOpen, out PublicCompatibilityReport evidence)
        {
            evidence=null;
            var metadata=typeof(PublicPBCordPackageAdapter).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Where(x=>x.Key=="RevitVersion").ToArray();
            if (metadata.Length!=1 || metadata[0].Value!=year) throw new InvalidDataException("Неверный год загрузчика.");
            var snapshot=VerifiedUpdateHandoff.ReverifyForHandoff(zipPath,release,PublicProduct.PBCord,
                year,selectedChannel,approvedCommit,trustedPublicKey);
            string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PBCord","PublicInspection",year);
            PublicPairPackageInspector.Validate(snapshot,PublicProduct.PBCord,year,root);
            string location=typeof(PublicPBCordPackageAdapter).Assembly.Location;
            if(string.IsNullOrEmpty(location)||!string.Equals(Path.GetFileName(location),"PBCord.Loader.dll",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Нестандартный путь загрузчика.");
            string dir=Path.GetDirectoryName(location);
            if(!string.Equals(Path.GetFileName(dir),"PBCord",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Нестандартная папка загрузчика.");
            evidence=PublicCompatibilityProbe.Compare(snapshot,Path.GetDirectoryName(dir));
            // Disk comparison is advisory. Candidate contract, loaded loader bytes,
            // reference graph and session/queue facts remain unverified.
            return VerifiedUpdateHandoff.PrepareDiagnostic(snapshot,PublicProduct.PBCord,year,
                installedChannel,Core.CurrentVersion,true,revitOpen);
        }
    }
}
