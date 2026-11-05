namespace OpcTagExplorer.Services;

public interface IUserInteraction
{
    bool ConfirmWrite(string message);
    void ShowError(string message);
    void CopyText(string text);
    string? ChooseExportPath(string format, string nodeName);
}
