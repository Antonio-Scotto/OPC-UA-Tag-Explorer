using System.Globalization;
using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using Opc.Ua;
using Opc.Ua.Client;
using Opc.Ua.Configuration;
using OpcTagExplorer.Models;

namespace OpcTagExplorer.Services;

public sealed class OpcUaClient : IOpcUaClient
{
    private ISession? _session;
    private readonly ITelemetryContext _telemetry = new ClientTelemetry();

    private sealed class ClientTelemetry : TelemetryContextBase
    {
        public ClientTelemetry() : base(NullLoggerFactory.Instance) { }
    }

    public bool IsConnected => _session?.Connected == true;
    public string Endpoint { get; private set; } = "";

    public async Task ConnectAsync(string endpointUrl)
    {
        if (string.IsNullOrWhiteSpace(endpointUrl))
            throw new ArgumentException("Inserisci un endpoint OPC UA.");
        if (!Uri.TryCreate(endpointUrl, UriKind.Absolute, out var uri) || string.IsNullOrWhiteSpace(uri.Host))
            throw new ArgumentException("Inserisci un endpoint OPC UA valido, ad esempio opc.tcp://localhost:4840.");

        Disconnect();
        var config = new ApplicationConfiguration
        {
            ApplicationName = "OPC UA Tag Explorer",
            ApplicationType = ApplicationType.Client,
            ApplicationUri = $"urn:{Utils.GetHostName()}:OpcTagExplorer",
            SecurityConfiguration = new SecurityConfiguration
            {
                ApplicationCertificate = new CertificateIdentifier
                {
                    StoreType = "Directory",
                    StorePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "OpcTagExplorer", "pki", "own"),
                    SubjectName = "CN=OPC UA Tag Explorer"
                },
                AutoAcceptUntrustedCertificates = true,
                RejectSHA1SignedCertificates = false
            },
            TransportQuotas = new TransportQuotas { OperationTimeout = 15000 },
            ClientConfiguration = new ClientConfiguration { DefaultSessionTimeout = 60000 }
        };
        await config.ValidateAsync(ApplicationType.Client);
        var application = new ApplicationInstance(config, _telemetry);
        if (!await application.CheckApplicationInstanceCertificatesAsync(false))
            throw new InvalidOperationException("Impossibile creare il certificato OPC UA del client.");

        config.CertificateManager!.AcceptError = (_, _) => true;
        var selected = await CoreClientUtils.SelectEndpointAsync(config, endpointUrl, false, 15000, _telemetry)
            ?? throw new InvalidOperationException("Il server non espone endpoint compatibili.");
        var endpoint = new ConfiguredEndpoint(null, selected, EndpointConfigurationExtensions.Create(config));
        _session = await new DefaultSessionFactory(_telemetry).CreateAsync(
            config, endpoint, false, "OPC UA Tag Explorer", 60000, null, ArrayOf<string>.Empty);
        Endpoint = endpointUrl;
    }

    public Task<List<OpcNode>> BrowseAsync() => GetChildrenAsync(new OpcNode
    {
        UaNodeId = ObjectIds.ObjectsFolder,
        DisplayName = "Objects",
        NodeId = ObjectIds.ObjectsFolder.ToString()
    });

    public async Task<List<OpcNode>> GetChildrenAsync(OpcNode parent)
    {
        var session = RequireSession();
        var browser = new Browser(session)
        {
            BrowseDirection = BrowseDirection.Forward,
            ReferenceTypeId = ReferenceTypeIds.HierarchicalReferences,
            IncludeSubtypes = true,
            NodeClassMask = (int)(NodeClass.Object | NodeClass.Variable)
        };
        var references = await browser.BrowseAsync(parent.UaNodeId!);
        var nodes = new List<OpcNode>();
        foreach (var reference in references.ToArray() ?? [])
        {
            var id = ExpandedNodeId.ToNodeId(reference.NodeId, session.NamespaceUris);
            if (id.IsNull) continue;
            var isVariable = reference.NodeClass == NodeClass.Variable;
            nodes.Add(new OpcNode
            {
                UaNodeId = id,
                DisplayName = reference.DisplayName.Text ?? id.ToString(),
                NodeId = id.ToString(),
                IsVariable = isVariable,
                Access = isVariable ? "Verifica permessi…" : "Lettura"
            });
        }
        return nodes;
    }

    public async Task<OpcNodeDetails> DescribeAsync(OpcNode node)
    {
        var reads = new ArrayOf<ReadValueId>(new ReadValueId[] {
            new() { NodeId = node.UaNodeId, AttributeId = Attributes.DataType },
            new() { NodeId = node.UaNodeId, AttributeId = Attributes.AccessLevel }
        });
        var response = await RequireSession().ReadAsync(null, 0, TimestampsToReturn.Neither, reads, CancellationToken.None);
        var values = response.Results;
        var dataType = values.Count > 0 && StatusCode.IsGood(values[0].StatusCode) ? values[0].WrappedValue.ToString() : null;
        var accessLevel = values.Count > 1 && StatusCode.IsGood(values[1].StatusCode)
            ? values[1].WrappedValue.GetByte(AccessLevels.CurrentRead) : AccessLevels.CurrentRead;
        var writable = (accessLevel & AccessLevels.CurrentWrite) != 0;
        return new OpcNodeDetails(dataType, writable, writable ? "Lettura / Scrittura" : "Sola lettura");
    }

    public async Task<OpcReadResult> ReadAsync(OpcNode node)
    {
        var value = await RequireSession().ReadValueAsync(node.UaNodeId!);
        return new OpcReadResult(FormatValue(value.WrappedValue), value.StatusCode.ToString(), value.SourceTimestamp.ToLocalTime());
    }

    public async Task WriteAsync(OpcNode node, string text)
    {
        var session = RequireSession();
        var oldValue = await session.ReadValueAsync(node.UaNodeId!);
        var request = new WriteValue
        {
            NodeId = node.UaNodeId,
            AttributeId = Attributes.Value,
            Value = new DataValue(ConvertValue(text, oldValue.WrappedValue))
        };
        var response = await session.WriteAsync(null, new ArrayOf<WriteValue>(new[] { request }), CancellationToken.None);
        if (StatusCode.IsBad(response.Results[0])) throw new ServiceResultException(response.Results[0]);
    }

    private static string? FormatValue(Variant value) => value.IsNull ? null : value.ToString();

    internal static Variant ConvertValue(string text, Variant old)
    {
        if (old.TypeInfo.ValueRank != ValueRanks.Scalar)
            throw new NotSupportedException("La scrittura di array non è supportata.");
        return old.TypeInfo.BuiltInType switch
        {
            BuiltInType.Boolean => Variant.From(bool.Parse(text)),
            BuiltInType.SByte => Variant.From(sbyte.Parse(text)),
            BuiltInType.Byte => Variant.From(byte.Parse(text)),
            BuiltInType.Int16 => Variant.From(short.Parse(text)),
            BuiltInType.UInt16 => Variant.From(ushort.Parse(text)),
            BuiltInType.Int32 => Variant.From(int.Parse(text)),
            BuiltInType.UInt32 => Variant.From(uint.Parse(text)),
            BuiltInType.Int64 => Variant.From(long.Parse(text)),
            BuiltInType.UInt64 => Variant.From(ulong.Parse(text)),
            BuiltInType.Float => Variant.From(float.Parse(text, CultureInfo.InvariantCulture)),
            BuiltInType.Double => Variant.From(double.Parse(text, CultureInfo.InvariantCulture)),
            BuiltInType.String => Variant.From(text),
            _ => throw new NotSupportedException("Scrittura supportata per valori Boolean, numerici e testo.")
        };
    }

    private ISession RequireSession() => _session?.Connected == true
        ? _session : throw new InvalidOperationException("Non sei connesso a un server OPC UA.");

    public void Disconnect()
    {
        var session = _session;
        _session = null;
        Endpoint = "";
        try { session?.CloseAsync(10000, true).GetAwaiter().GetResult(); }
        finally { session?.Dispose(); }
    }

    public void Dispose() => Disconnect();
}
