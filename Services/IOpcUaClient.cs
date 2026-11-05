using OpcTagExplorer.Models;

namespace OpcTagExplorer.Services;

public interface IOpcUaClient : IDisposable
{
    bool IsConnected { get; }
    string Endpoint { get; }
    Task ConnectAsync(string endpointUrl);
    Task<List<OpcNode>> BrowseAsync();
    Task<List<OpcNode>> GetChildrenAsync(OpcNode parent);
    Task<OpcNodeDetails> DescribeAsync(OpcNode node);
    Task<OpcReadResult> ReadAsync(OpcNode node);
    Task WriteAsync(OpcNode node, string text);
    void Disconnect();
}
