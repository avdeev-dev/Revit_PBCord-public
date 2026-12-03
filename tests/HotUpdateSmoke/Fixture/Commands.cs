using Autodesk.Revit.UI;
using Autodesk.Revit.DB;
namespace PBCord {
 public class ClearHeightCommand:IExternalCommand {public virtual Result Execute(ExternalCommandData d,ref string m,ElementSet e)=>Result.Succeeded;}
 public class LowHeightCommand:ClearHeightCommand {
 public LowHeightCommand(){
#if BROKEN
 throw new System.InvalidOperationException("fixture constructor");
#endif
 }}
 public class AbCeilingCommand:ClearHeightCommand {
#if EXECFAIL
 public override Result Execute(ExternalCommandData d,ref string m,ElementSet e){throw new System.InvalidOperationException("fixture execution");}
#endif
 }
 public class LowHeightEditCommand:ClearHeightCommand {}
}