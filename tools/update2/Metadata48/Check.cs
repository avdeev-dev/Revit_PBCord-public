using System;
using WFAS.Update.PortMetadata;
namespace System.Runtime.CompilerServices { internal static class IsExternalInit {} }
namespace WFAS.Port.Metadata48
{
    public static class Check
    {
        public static bool Verify(byte[] active,byte[] candidate,string product,string hash,
            string activeVersion,string targetVersion,bool rollback)
        {
            var baseline=HotContractPeGate.InspectCore(active,product,"2024",null,null,null);
            if(baseline.Version!=Version.Parse(activeVersion)||!string.Equals(baseline.Digest,hash,StringComparison.OrdinalIgnoreCase))return false;
            var target=Version.Parse(targetVersion);
            if(rollback?target>=baseline.Version:target<=baseline.Version)return false;
            var next=HotContractPeGate.InspectCore(candidate,product,"2024",null,baseline,rollback?null:baseline.Version);
            return next.Version==target;
        }
    }
}
