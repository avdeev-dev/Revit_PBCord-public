using System.Linq;
using System.Collections.Generic;
using Autodesk.Revit.DB;
namespace PBCord { public static class SystemLegendService {
        public static List<TextNoteType> TextTypes(Document doc) =>
            new FilteredElementCollector(doc).OfClass(typeof(TextNoteType)).Cast<TextNoteType>()
                .OrderBy(t => t.Name, NaturalComparer.Instance).ToList();

        public static double TextSizeMm(TextNoteType t) =>
            U.ToMm(t.get_Parameter(BuiltInParameter.TEXT_SIZE)?.AsDouble() ?? 0);

}}
