using System.IO;
using System.Windows;
using Microsoft.Win32;
using OpcTagExplorer.Views;

namespace OpcTagExplorer.Services;

public sealed class UserInteraction(Func<Window> owner) : IUserInteraction
{
    public bool ConfirmWrite(string message) => Show("Conferma scrittura", message, true);
    public void ShowError(string message) => Show("Operazione non riuscita", message, false);
    public void CopyText(string text) => Clipboard.SetText(text);

    private bool Show(string title, string message, bool confirmation)
    {
        var dialog = new ThemedDialog(title, message, confirmation) { Owner = owner() };
        return dialog.ShowDialog() == true;
    }

    public string? ChooseExportPath(string format, string nodeName)
    {
        var safeName = string.Concat(nodeName.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        var dialog = new SaveFileDialog
        {
            Filter = format == "csv" ? "File CSV (*.csv)|*.csv" : "File JSON (*.json)|*.json",
            DefaultExt = "." + format,
            AddExtension = true,
            FileName = $"opc-{safeName}-{DateTime.Now:yyyyMMdd-HHmmss}.{format}"
        };
        return dialog.ShowDialog(owner()) == true ? dialog.FileName : null;
    }
}
