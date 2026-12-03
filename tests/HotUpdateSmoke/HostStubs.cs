namespace Autodesk.Revit.DB { public class Document {public bool IsModifiable{get;set;}} public class ElementSet {} }
namespace Autodesk.Revit.UI {
 public enum Result {Succeeded,Failed,Cancelled}
 public interface IExternalCommand {Result Execute(ExternalCommandData d,ref string m,Autodesk.Revit.DB.ElementSet e);}
 public class HostApplication {public string VersionNumber=StorageProbe.Year;public System.Collections.Generic.List<Autodesk.Revit.DB.Document> Documents=new();}
 public class UIApplication {public HostApplication Application=new();}
 public class ExternalCommandData {public UIApplication Application=new();}
}