namespace Autodesk.Revit.DB {
 public enum TransactionStatus { Uninitialized,Started,Committed,RolledBack,Error }
 public class Document {
  public bool IsValidObject=true,IsReadOnly,IsModifiable;
  public bool FailStart,FailCommit,FailRollback;
  public int Starts,Commits,Rollbacks,Disposals;
 }
 public class Transaction:System.IDisposable {
  protected Document doc; TransactionStatus state;
  public Transaction(Document d,string name){doc=d;}
  public TransactionStatus Start(){doc.Starts++;return state=doc.FailStart?TransactionStatus.Error:TransactionStatus.Started;}
  public TransactionStatus Commit(){doc.Commits++;return doc.FailCommit?TransactionStatus.Error:state=TransactionStatus.Committed;}
  public TransactionStatus RollBack(){doc.Rollbacks++;return doc.FailRollback?TransactionStatus.Error:state=TransactionStatus.RolledBack;}
  public TransactionStatus GetStatus()=>state;
  public void Dispose(){doc.Disposals++;}
 }
 public class TransactionGroup:Transaction {
  public TransactionGroup(Document d,string name):base(d,name){}
  public TransactionStatus Assimilate()=>Commit();
 }
}
namespace Autodesk.Revit.DB {
 public class ViewPlan {
  public bool IsValidObject=true,IsTemplate;
  public Document Document;
  public int Id;
 }
}
namespace Autodesk.Revit.UI {
 public class UIApplication { public UIDocument ActiveUIDocument; }
 public class UIDocument { public Autodesk.Revit.DB.Document Document; public Autodesk.Revit.DB.ViewPlan ActiveView; }
}
