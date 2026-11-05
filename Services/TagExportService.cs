using System.IO;
using System.Text;
using System.Text.Json;
using OpcTagExplorer.Models;

namespace OpcTagExplorer.Services;

public static class TagExportService
{
    public static Task ExportAsync(TagSnapshot snapshot, string format, string path)
    {
        var content = format switch
        {
            "json" => JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }),
            "csv" => "Nome;NodeId;Tipo;Accesso;Stato;Valore;Qualità e timestamp;Esportato il" + Environment.NewLine +
                string.Join(';', new[] { snapshot.Name, snapshot.NodeId, snapshot.Type, snapshot.Access,
                    snapshot.Status, snapshot.Value, snapshot.QualityAndTimestamp, snapshot.ExportedAt.ToString("O") }
                    .Select(value => '"' + value.Replace("\"", "\"\"") + '"')),
            _ => throw new ArgumentException("Formato di esportazione non supportato.", nameof(format))
        };
        return File.WriteAllTextAsync(path, content, new UTF8Encoding(true));
    }
}
