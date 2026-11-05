using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using OpcTagExplorer.Infrastructure;
using OpcTagExplorer.Services;
using OpcTagExplorer.ViewModels;

namespace OpcTagExplorer;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private bool _closed;
    private bool _closing;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel = new MainViewModel(new OpcUaClient(), new UserInteraction(() => this));
    }

    private async void NodesTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e) =>
        await _viewModel.SelectNodeAsync(e.NewValue as NodeViewModel);

    private async void NodesTree_Expanded(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is TreeViewItem { DataContext: NodeViewModel node })
            await _viewModel.LoadChildrenAsync(node);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowTheme.Apply(this);
    }

    protected override async void OnClosing(CancelEventArgs e)
    {
        if (!_closed)
        {
            e.Cancel = true;
            base.OnClosing(e);
            if (_closing) return;
            _closing = true;
            IsEnabled = false;
            try { await _viewModel.CloseAsync(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
            finally { _closed = true; _ = Dispatcher.BeginInvoke(new Action(Close)); }
            return;
        }
        base.OnClosing(e);
    }
}
