using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using OpcTagExplorer;
using OpcTagExplorer.Infrastructure;
using OpcTagExplorer.Models;
using OpcTagExplorer.Services;
using OpcTagExplorer.ViewModels;
using OpcTagExplorer.Views;
using Opc.Ua;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var dispatcher = Dispatcher.CurrentDispatcher;
        dispatcher.InvokeAsync(async () =>
        {
            try { await RunChecks(); Console.WriteLine("PASS: tutti i controlli completati."); }
            catch (Exception ex) { Console.Error.WriteLine(ex); Environment.ExitCode = 1; }
            finally { dispatcher.BeginInvokeShutdown(DispatcherPriority.Background); }
        });
        Dispatcher.Run();
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        Console.WriteLine("PASS: " + message);
    }

    private static OpcNode Tag(string name) => new() { DisplayName = name, NodeId = "ns=2;s=" + name, IsVariable = true };

    private static async Task RunChecks()
    {
        Check(OpcUaClient.ConvertValue("12.5", Variant.From(0.0)).GetDouble() == 12.5,
            "OPC UA 2.0.1 conserva il tipo Double in scrittura");
        Check(OpcUaClient.ConvertValue("true", Variant.From(false)).GetBoolean(),
            "OPC UA 2.0.1 conserva il tipo Boolean in scrittura");
        Check(OpcUaClient.ConvertValue("-123", Variant.From(0)).GetInt32() == -123,
            "OPC UA 2.0.1 conserva il tipo Int32 in scrittura");
        try
        {
            OpcUaClient.ConvertValue("invalid", Variant.From(0));
            throw new InvalidOperationException("Numero non valido accettato.");
        }
        catch (FormatException) { Console.WriteLine("PASS: valore numerico non valido rifiutato prima della scrittura"); }

        var parent = new NodeViewModel(Tag("root"));
        parent.Children.Clear();
        var first = new NodeViewModel(Tag("match one"));
        var second = new NodeViewModel(Tag("other"));
        var third = new NodeViewModel(Tag("match three"));
        parent.Children.Add(first); parent.Children.Add(second); parent.Children.Add(third);
        parent.ApplyFilter("other");
        parent.ApplyFilter("match");
        Check(first.IsVisible && !second.IsVisible && third.IsVisible, "ricerca aggiorna tutti i fratelli");
        parent.ApplyFilter("");
        Check(parent.Children.All(c => c.IsVisible), "ricerca vuota ripristina tutti i nodi");

        var client = new FakeClient();
        var interaction = new FakeInteraction();
        var vm = new MainViewModel(client, interaction);
        Check(!vm.ReadCommand.CanExecute(null) && !vm.ExportCommand.CanExecute("csv"), "comandi disabilitati senza connessione/selezione");
        await vm.ConnectCommand.ExecuteAsync();
        Check(vm.IsConnected && vm.Nodes.Count == 2 && !vm.ConnectCommand.CanExecute(null), "connessione e caricamento radice");

        await vm.SelectNodeAsync(vm.Nodes[0]);
        Check(vm.CanWrite && vm.CurrentValue == "A value", "lettura e permessi del tag scrivibile");
        vm.WriteValue = "123";
        interaction.Confirm = false;
        await vm.WriteCommand.ExecuteAsync();
        Check(client.Writes == 0, "annullamento popup non esegue scritture");
        interaction.Confirm = true;
        await vm.WriteCommand.ExecuteAsync();
        Check(client.Writes == 1 && client.LastWrite == "123", "conferma esegue una sola scrittura");

        await vm.SelectNodeAsync(vm.Nodes[1]);
        Check(!vm.CanWrite && !vm.WriteCommand.CanExecute(null) && vm.WriteValue == "", "cambio tag azzera input e permessi scrittura");

        client.PendingRead = new TaskCompletionSource<OpcReadResult>();
        var reading = vm.ReadCommand.ExecuteAsync();
        var selecting = vm.SelectNodeAsync(vm.Nodes[0]);
        client.PendingRead.SetResult(new OpcReadResult("STALE", "Good", DateTime.Now));
        client.PendingRead = null;
        await Task.WhenAll(reading, selecting);
        Check(vm.NodeName == "A" && vm.CurrentValue == "A value", "risposta lettura precedente non sovrascrive il nuovo tag");

        client.FailBrowseChildren = true;
        await vm.LoadChildrenAsync(vm.Nodes[0]);
        Check(!vm.Nodes[0].ChildrenLoaded, "errore espansione consente un nuovo tentativo");
        client.FailBrowseChildren = false;
        await vm.LoadChildrenAsync(vm.Nodes[0]);
        Check(vm.Nodes[0].ChildrenLoaded && vm.Nodes[0].Children[0].DisplayName == "child", "espansione riuscita dopo errore");

        vm.IsMonitoring = true;
        await vm.DisconnectCommand.ExecuteAsync();
        Check(!vm.IsMonitoring && vm.Nodes.Count == 0 && vm.NodeName == "—" && !vm.CanRead, "disconnessione ripulisce timer, albero e selezione");
        await vm.CloseAsync();
        Check(client.Disposed && !vm.ConnectCommand.CanExecute(null), "chiusura rilascia client e disabilita comandi");

        var release = new TaskCompletionSource();
        var calls = 0;
        var command = new AsyncCommand(async _ => { calls++; await release.Task; }, ex => throw ex);
        var running = command.ExecuteAsync();
        await command.ExecuteAsync();
        Check(calls == 1 && !command.CanExecute(null), "comando asincrono impedisce doppia esecuzione");
        release.SetResult(); await running;

        var folder = Path.Combine(Path.GetTempPath(), "OpcTagExplorer-checks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var snapshot = new TagSnapshot("Temperatura;\"A\"", "ns=2;s=T", "Double", "Sola lettura", "Tag", "20\n21", "Good", DateTime.Now);
            var csv = Path.Combine(folder, "tag.csv");
            var json = Path.Combine(folder, "tag.json");
            await TagExportService.ExportAsync(snapshot, "csv", csv);
            await TagExportService.ExportAsync(snapshot, "json", json);
            Check((await File.ReadAllTextAsync(csv)).Contains("\"Temperatura;\"\"A\"\"\""), "CSV protegge separatori e virgolette");
            var roundTrip = JsonSerializer.Deserialize<TagSnapshot>(await File.ReadAllTextAsync(json));
            Check(roundTrip == snapshot, "JSON conserva dati e timestamp");
        }
        finally { Directory.Delete(folder, true); }

        var app = new Application();
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("/OpcTagExplorer;component/Themes/Dark.xaml", UriKind.Relative)
        });
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var window = new MainWindow();
        window.Show();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var endpoint = (TextBox)window.FindName("EndpointText");
        Check(endpoint.SelectionTextBrush.ToString() == "#FFFFFFFF" && endpoint.SelectionBrush.ToString() == "#FF285780" && endpoint.SelectionOpacity == 0.4,
            "tema selezione: testo bianco su sfondo blu");
        Check(endpoint.ContextMenu is not null && endpoint.ContextMenu.Items.Count == 5, "menu contestuale personalizzato presente");
        var dialog = new ThemedDialog("Conferma scrittura", "Messaggio di verifica", true) { Owner = window };
        dialog.Show();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Check(!((Button)dialog.FindName("AcceptAction")).IsDefault && ((Button)dialog.FindName("CancelAction")).IsFocused,
            "popup scrittura mette a fuoco Annulla e non conferma implicitamente");
        dialog.Close();
        window.Close();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Check(!window.IsVisible, "chiusura finestra completa senza errori");
    }
}

internal sealed class FakeInteraction : IUserInteraction
{
    public bool Confirm { get; set; }
    public bool ConfirmWrite(string message) => Confirm;
    public void ShowError(string message) => throw new InvalidOperationException("Errore inatteso: " + message);
    public void CopyText(string text) { }
    public string? ChooseExportPath(string format, string nodeName) => null;
}

internal sealed class FakeClient : IOpcUaClient
{
    public bool IsConnected { get; private set; }
    public string Endpoint { get; private set; } = "";
    public int Writes { get; private set; }
    public string? LastWrite { get; private set; }
    public bool Disposed { get; private set; }
    public bool FailBrowseChildren { get; set; }
    public TaskCompletionSource<OpcReadResult>? PendingRead { get; set; }
    public Task ConnectAsync(string endpointUrl) { IsConnected = true; Endpoint = endpointUrl; return Task.CompletedTask; }
    public Task<List<OpcNode>> BrowseAsync() => Task.FromResult(new List<OpcNode>
    {
        new() { DisplayName = "A", NodeId = "A", IsVariable = true },
        new() { DisplayName = "B", NodeId = "B", IsVariable = true }
    });
    public Task<List<OpcNode>> GetChildrenAsync(OpcNode parent) => FailBrowseChildren
        ? Task.FromException<List<OpcNode>>(new IOException("Errore simulato"))
        : Task.FromResult(new List<OpcNode> { new() { DisplayName = "child", NodeId = "child" } });
    public Task<OpcNodeDetails> DescribeAsync(OpcNode node) => Task.FromResult(new OpcNodeDetails("String", node.DisplayName == "A", "Accesso test"));
    public Task<OpcReadResult> ReadAsync(OpcNode node) => PendingRead?.Task ?? Task.FromResult(new OpcReadResult(node.DisplayName + " value", "Good", DateTime.Now));
    public Task WriteAsync(OpcNode node, string text) { Writes++; LastWrite = text; return Task.CompletedTask; }
    public void Disconnect() { IsConnected = false; Endpoint = ""; }
    public void Dispose() { Disconnect(); Disposed = true; }
}
