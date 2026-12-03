using System;
using System.Windows.Input;
namespace WFAS.Mvvm
{
    public sealed class RelayCommand : ICommand
    {
        private readonly Action execute;
        private readonly Func<bool> canExecute;
        public RelayCommand(Action execute,Func<bool> canExecute=null)
        { this.execute=execute??throw new ArgumentNullException(nameof(execute));this.canExecute=canExecute; }
        public event EventHandler CanExecuteChanged;
        public bool CanExecute(object parameter)=>canExecute==null||canExecute();
        public void Execute(object parameter){if(CanExecute(parameter))execute();}
        public void Refresh()=>CanExecuteChanged?.Invoke(this,EventArgs.Empty);
    }
}
