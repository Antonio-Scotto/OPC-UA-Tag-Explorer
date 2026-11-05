using System.Collections.ObjectModel;
using System.Windows.Threading;
using OpcTagExplorer.Infrastructure;
using OpcTagExplorer.Models;
using OpcTagExplorer.Services;

namespace OpcTagExplorer.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly IOpcUaClient _client;
    private readonly IUserInteraction _interaction;
    private readonly SemaphoreSlim _operation = new(1, 1);
    private readonly DispatcherTimer _monitorTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly List<AsyncCommand> _commands = [];
    private string _endpoint = "opc.tcp://localhost:4840";
    private string _search = "";
    private string _writeValue = "";
    private string _status = "Pronto. Inserisci un endpoint OPC UA e connettiti.";
    private string _nodeMeta = "—";
    private string _currentValue = "Seleziona un tag";
    private string _valueInfo = "";
    private bool _isBusy;
    private bool _isReading;
    private bool _isMonitoring;
    private bool _disposed;
    private int _selectionVersion;
    private int _treeVersion;
    private NodeViewModel? _selectedNode;

    public MainViewModel(IOpcUaClient client, IUserInteraction interaction)
    {
        _client = client;
        _interaction = interaction;
        ConnectCommand = Command(_ => RunBusyAsync(ConnectAsync), _ => !IsBusy && !IsConnected && !string.IsNullOrWhiteSpace(Endpoint));
        DisconnectCommand = Command(_ => RunBusyAsync(DisconnectAsync), _ => !IsBusy && IsConnected);
        RefreshCommand = Command(_ => RunBusyAsync(RefreshAsync), _ => !IsBusy && IsConnected);
        ReadCommand = Command(_ => ReadSelectedAsync(), _ => CanRead && !_isReading);
        WriteCommand = Command(_ => RunBusyAsync(WriteSelectedAsync), _ => CanWrite && !string.IsNullOrWhiteSpace(WriteValue));
        ExportCommand = Command(ExportAsync, p => !IsBusy && SelectedNode?.Node is not null && p is "csv" or "json");
        CopyCommand = new RelayCommand(p =>
        {
            if (p is not string text || string.IsNullOrWhiteSpace(text) || text == "—") return;
            try { _interaction.CopyText(text); Status = "Copiato negli appunti."; }
            catch (Exception ex) { ReportError(ex); }
        });
        _monitorTimer.Tick += MonitorTick;
    }

    public ObservableCollection<NodeViewModel> Nodes { get; } = [];
    public AsyncCommand ConnectCommand { get; }
    public AsyncCommand DisconnectCommand { get; }
    public AsyncCommand RefreshCommand { get; }
    public AsyncCommand ReadCommand { get; }
    public AsyncCommand WriteCommand { get; }
    public AsyncCommand ExportCommand { get; }
    public RelayCommand CopyCommand { get; }
    public string Endpoint { get => _endpoint; set { if (SetProperty(ref _endpoint, value)) NotifyState(); } }
    public string Search { get => _search; set { if (SetProperty(ref _search, value)) ApplyFilter(); } }
    public string WriteValue { get => _writeValue; set { if (SetProperty(ref _writeValue, value)) WriteCommand.NotifyCanExecuteChanged(); } }
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    public string NodeMeta { get => _nodeMeta; private set => SetProperty(ref _nodeMeta, value); }
    public string CurrentValue { get => _currentValue; private set => SetProperty(ref _currentValue, value); }
    public string ValueInfo { get => _valueInfo; private set => SetProperty(ref _valueInfo, value); }
    public NodeViewModel? SelectedNode => _selectedNode;
    public string NodeName => SelectedNode?.Node?.DisplayName ?? "—";
    public string NodeId => SelectedNode?.Node?.NodeId ?? "—";
    public string NodeStatus => SelectedNode?.Node is { } node ? node.IsVariable ? "Tag OPC UA" : "Nodo di navigazione" : "—";
    public bool IsBusy { get => _isBusy; private set { if (SetProperty(ref _isBusy, value)) NotifyState(); } }
    public bool IsConnected => _client.IsConnected;
    public bool IsEndpointReadOnly => IsBusy || IsConnected;
    public bool CanBrowse => !IsBusy && !_disposed;
    public bool CanRead => !IsBusy && !_disposed && IsConnected && SelectedNode?.Node?.IsVariable == true;
    public bool CanWrite => CanRead && SelectedNode?.Node?.CanWrite == true;
    public string ConnectionState => IsBusy && !IsConnected ? "Connessione…" : IsConnected ? "Connesso" : "Disconnesso";
    public bool IsMonitoring
    {
        get => _isMonitoring;
        set
        {
            if (!SetProperty(ref _isMonitoring, value)) return;
            if (value) { _monitorTimer.Start(); Status = "Aggiornamento automatico ogni secondo attivo."; }
            else { _monitorTimer.Stop(); Status = "Aggiornamento automatico disattivato."; }
        }
    }

    private AsyncCommand Command(Func<object?, Task> execute, Predicate<object?> canExecute)
    {
        var command = new AsyncCommand(execute, ReportError, p => !_disposed && canExecute(p));
        _commands.Add(command);
        return command;
    }

    private void NotifyState()
    {
        foreach (var property in new[] { nameof(IsConnected), nameof(IsEndpointReadOnly), nameof(CanBrowse),
                     nameof(CanRead), nameof(CanWrite), nameof(ConnectionState) }) OnPropertyChanged(property);
        foreach (var command in _commands) command.NotifyCanExecuteChanged();
    }

    private async Task RunBusyAsync(Func<Task> action)
    {
        IsBusy = true;
        await _operation.WaitAsync();
        try { if (!_disposed) await action(); }
        finally { _operation.Release(); IsBusy = false; }
    }

    private async Task ConnectAsync()
    {
        Status = "Connessione in corso…";
        await _client.ConnectAsync(Endpoint.Trim());
        await ReloadTreeAsync();
        Status = "Connesso a " + _client.Endpoint;
    }

    private async Task DisconnectAsync()
    {
        IsMonitoring = false;
        await Task.Run(_client.Disconnect);
        _treeVersion++;
        Nodes.Clear();
        ClearSelection();
        Status = "Disconnesso.";
    }

    private async Task RefreshAsync()
    {
        Status = "Scansione dei nodi…";
        await ReloadTreeAsync();
        Status = "Scansione completata.";
    }

    private async Task ReloadTreeAsync()
    {
        _treeVersion++;
        Nodes.Clear();
        ClearSelection();
        var nodes = await _client.BrowseAsync();
        if (_disposed) return;
        foreach (var node in nodes) Nodes.Add(new NodeViewModel(node));
        ApplyFilter();
    }

    public async Task LoadChildrenAsync(NodeViewModel item)
    {
        if (item.Node is null || item.ChildrenLoaded || item.IsLoading || _disposed) return;
        item.IsLoading = true;
        var version = _treeVersion;
        await _operation.WaitAsync();
        try
        {
            if (_disposed || version != _treeVersion || !IsConnected) return;
            var children = await _client.GetChildrenAsync(item.Node);
            if (_disposed || version != _treeVersion) return;
            item.ChildrenLoaded = true;
            item.Children.Clear();
            foreach (var child in children) item.Children.Add(new NodeViewModel(child));
            ApplyFilter();
        }
        catch (Exception ex)
        {
            if (!_disposed && version == _treeVersion)
            {
                item.Children.Clear();
                item.Children.Add(new NodeViewModel(null, "Errore. Chiudi e riapri per riprovare."));
                Status = "Impossibile esplorare: " + ex.Message;
            }
        }
        finally { item.IsLoading = false; _operation.Release(); }
    }

    public async Task SelectNodeAsync(NodeViewModel? item)
    {
        if (_disposed) return;
        ClearSelection();
        _selectedNode = item?.Node is not null ? item : null;
        OnPropertyChanged(nameof(SelectedNode));
        OnPropertyChanged(nameof(NodeName));
        OnPropertyChanged(nameof(NodeId));
        OnPropertyChanged(nameof(NodeStatus));
        NotifyState();
        if (SelectedNode?.Node is not { } node) return;
        var version = _selectionVersion;
        if (!node.IsVariable)
        {
            NodeMeta = "Oggetto / Navigazione";
            CurrentValue = "Nodo di navigazione";
            return;
        }
        node.CanWrite = false;
        NotifyState();
        await _operation.WaitAsync();
        try
        {
            if (!IsCurrent(node, version)) return;
            var details = await _client.DescribeAsync(node);
            if (!IsCurrent(node, version)) return;
            node.DataType = details.DataType;
            node.Access = details.Access;
            node.CanWrite = details.CanWrite;
            NodeMeta = $"{node.DataType ?? "Tipo non esposto"} / {node.Access}";
        }
        catch (Exception ex)
        {
            if (IsCurrent(node, version)) { NodeMeta = "Permessi non disponibili"; Status = ex.Message; }
        }
        finally { _operation.Release(); NotifyState(); }
        if (IsCurrent(node, version)) await ReadSelectedAsync();
    }

    private bool IsCurrent(OpcNode node, int version) =>
        !_disposed && version == _selectionVersion && ReferenceEquals(SelectedNode?.Node, node) && IsConnected;

    private async Task ReadSelectedAsync()
    {
        if (!CanRead || _isReading || SelectedNode?.Node is not { } node) return;
        var version = _selectionVersion;
        _isReading = true;
        NotifyState();
        await _operation.WaitAsync();
        try
        {
            if (!IsCurrent(node, version)) return;
            var value = await _client.ReadAsync(node);
            if (!IsCurrent(node, version)) return;
            CurrentValue = value.Value ?? "(null)";
            ValueInfo = $"Qualità: {value.Status}   •   Timestamp: {value.Timestamp:dd/MM/yyyy HH:mm:ss.fff}";
        }
        catch (Exception ex) { if (IsCurrent(node, version)) Status = "Lettura fallita: " + ex.Message; }
        finally { _isReading = false; _operation.Release(); NotifyState(); }
    }

    private async Task WriteSelectedAsync()
    {
        if (SelectedNode?.Node is not { CanWrite: true } node) return;
        var text = WriteValue;
        if (!_interaction.ConfirmWrite($"Scrivere '{text}' su {node.DisplayName}?\n\nNodeId: {node.NodeId}")) return;
        await _client.WriteAsync(node, text);
        Status = "Valore scritto.";
        var value = await _client.ReadAsync(node);
        if (!_disposed && ReferenceEquals(SelectedNode?.Node, node))
        {
            CurrentValue = value.Value ?? "(null)";
            ValueInfo = $"Qualità: {value.Status}   •   Timestamp: {value.Timestamp:dd/MM/yyyy HH:mm:ss.fff}";
        }
    }

    private async Task ExportAsync(object? parameter)
    {
        if (parameter is not string format || SelectedNode?.Node is not { } node) return;
        var snapshot = new TagSnapshot(node.DisplayName, node.NodeId, node.DataType ?? "", node.Access,
            NodeStatus, CurrentValue, ValueInfo, DateTime.Now);
        var path = _interaction.ChooseExportPath(format, node.DisplayName);
        if (path is null) return;
        await TagExportService.ExportAsync(snapshot, format, path);
        if (!_disposed) Status = "Dati esportati: " + path;
    }

    private void ApplyFilter() { foreach (var node in Nodes) node.ApplyFilter(Search.Trim()); }

    private void ClearSelection()
    {
        _selectionVersion++;
        _selectedNode = null;
        WriteValue = "";
        NodeMeta = "—";
        CurrentValue = "Seleziona un tag";
        ValueInfo = "";
        foreach (var property in new[] { nameof(SelectedNode), nameof(NodeName), nameof(NodeId), nameof(NodeStatus) })
            OnPropertyChanged(property);
        NotifyState();
    }

    private void ReportError(Exception ex)
    {
        if (_disposed) return;
        Status = "Operazione fallita: " + ex.Message;
        NotifyState();
        _interaction.ShowError(ex.Message);
    }

    private async void MonitorTick(object? sender, EventArgs e) => await ReadSelectedAsync();

    public async Task CloseAsync()
    {
        if (_disposed) return;
        _disposed = true;
        _selectionVersion++;
        _treeVersion++;
        _monitorTimer.Stop();
        _monitorTimer.Tick -= MonitorTick;
        NotifyState();
        await _operation.WaitAsync();
        try { await Task.Run(_client.Dispose); }
        finally { _operation.Release(); }
    }
}
