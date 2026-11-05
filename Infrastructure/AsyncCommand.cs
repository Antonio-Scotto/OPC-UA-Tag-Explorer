using System.Windows.Input;

namespace OpcTagExplorer.Infrastructure;

public sealed class AsyncCommand(
    Func<object?, Task> execute,
    Action<Exception> onError,
    Predicate<object?>? canExecute = null) : ICommand
{
    private bool _isRunning;
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => !_isRunning && (canExecute?.Invoke(parameter) ?? true);
    public async void Execute(object? parameter) => await ExecuteAsync(parameter);

    public async Task ExecuteAsync(object? parameter = null)
    {
        if (!CanExecute(parameter)) return;
        _isRunning = true;
        NotifyCanExecuteChanged();
        try { await execute(parameter); }
        catch (Exception ex) { onError(ex); }
        finally { _isRunning = false; NotifyCanExecuteChanged(); }
    }

    public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
