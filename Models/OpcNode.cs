using Opc.Ua;

namespace OpcTagExplorer.Models;

public sealed class OpcNode
{
    internal NodeId UaNodeId { get; init; }
    public required string DisplayName { get; init; }
    public required string NodeId { get; init; }
    public string? DataType { get; set; }
    public string Access { get; set; } = "Lettura";
    public bool IsVariable { get; init; }
    public bool CanWrite { get; set; }
}

public record OpcReadResult(string? Value, string Status, DateTime Timestamp);
public record OpcNodeDetails(string? DataType, bool CanWrite, string Access);
public record TagSnapshot(string Name, string NodeId, string Type, string Access,
    string Status, string Value, string QualityAndTimestamp, DateTime ExportedAt);
