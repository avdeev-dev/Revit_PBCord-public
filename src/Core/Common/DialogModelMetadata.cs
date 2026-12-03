using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;

namespace PBCord
{
    // Per settings window, not static or shared with background threads.
    // The modal Revit command owns all document access; only scalar data is cached.
    internal sealed class DialogModelMetadata
    {
        readonly DialogMemo<Document,List<(long id,string name,int count)>> categories =
            new DialogMemo<Document,List<(long id,string name,int count)>>();
        readonly DialogMemo<(Document doc,long category),List<(string name,int count)>> targetWorksets =
            new DialogMemo<(Document,long),List<(string,int)>>();
        readonly DialogMemo<Document,List<string>> worksetNames =
            new DialogMemo<Document,List<string>>();

        internal List<(long id,string name,int count)> Categories(Document doc) =>
            doc==null ? new List<(long,string,int)>() :
            categories.Get(doc,()=>AbCeilingService.CeilingCategories(doc));
        internal List<(string name,int count)> TargetWorksets(Document doc,long category) =>
            doc==null ? new List<(string,int)>() :
            targetWorksets.Get((doc,category),()=>LowHeightService.TargetWorksets(doc,category));
        internal List<string> WorksetNames(Document doc) =>
            doc==null ? new List<string>() :
            worksetNames.Get(doc,()=>LowHeightService.WorksetNames(new[]{doc}));
        internal void Clear()
        {
            categories.Clear();
            targetWorksets.Clear();
            worksetNames.Clear();
        }
        internal void Record(WFAS.Diagnostics.RunDiagnostics diagnostics)
        {
            diagnostics.Metric("metadata_cache_hits",categories.Hits+targetWorksets.Hits+worksetNames.Hits);
            diagnostics.Metric("metadata_cache_misses",categories.Misses+targetWorksets.Misses+worksetNames.Misses);
            diagnostics.Metric("metadata_collect_ms",categories.ElapsedMs+targetWorksets.ElapsedMs+worksetNames.ElapsedMs);
        }
    }
}
