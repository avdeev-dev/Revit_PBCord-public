using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace PBCord
{
    // Called only on the Revit UI thread in the command's API context.
    internal static class CheckContext
    {
        internal static bool IsCurrent(UIApplication app, Document document, ViewPlan original)
        {
            if (!IsUsableView(document, original)) return false;
            var active = app?.ActiveUIDocument;
            return active != null && object.Equals(active.Document, document) &&
                active.ActiveView is ViewPlan plan && IsUsableView(document, plan) &&
                object.Equals(plan.Id, original.Id);
        }

        internal static bool CanWrite(Document document) =>
            document != null && document.IsValidObject && !document.IsReadOnly && !document.IsModifiable;

        internal static bool IsUsableView(Document document, ViewPlan view) =>
            document != null && document.IsValidObject && view != null && view.IsValidObject &&
            !view.IsTemplate && object.Equals(view.Document, document);
    }
}
