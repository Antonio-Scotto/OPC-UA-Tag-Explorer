using System.Windows;
using OpcTagExplorer.Infrastructure;

namespace OpcTagExplorer.Views;

public partial class ThemedDialog : Window
{
    public ThemedDialog(string title, string message, bool confirmation)
    {
        InitializeComponent();
        Title = Heading.Text = title;
        Message.Text = message;
        CancelAction.Visibility = confirmation ? Visibility.Visible : Visibility.Collapsed;
        AcceptAction.Content = confirmation ? "Scrivi valore" : "OK";
        AcceptAction.IsDefault = !confirmation;
        Loaded += (_, _) => { if (confirmation) CancelAction.Focus(); else AcceptAction.Focus(); };
        SourceInitialized += (_, _) => WindowTheme.Apply(this);
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Escape) { DialogResult = false; e.Handled = true; }
        };
    }

    private void Accept_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
