using System.Collections.ObjectModel;
using OpcTagExplorer.Infrastructure;
using OpcTagExplorer.Models;

namespace OpcTagExplorer.ViewModels;

public sealed class NodeViewModel : ObservableObject
{
    private bool _isExpanded;
    private bool _isVisible = true;
    private string _displayName;

    public NodeViewModel(OpcNode? node, string? placeholder = null)
    {
        Node = node;
        _displayName = node?.DisplayName ?? placeholder ?? "Apri per caricare…";
        if (node is not null) Children.Add(new NodeViewModel(null));
    }

    public OpcNode? Node { get; }
    public string DisplayName { get => _displayName; set => SetProperty(ref _displayName, value); }
    public bool IsPlaceholder => Node is null;
    public bool ChildrenLoaded { get; set; }
    public bool IsLoading { get; set; }
    public ObservableCollection<NodeViewModel> Children { get; } = [];
    public bool IsExpanded { get => _isExpanded; set => SetProperty(ref _isExpanded, value); }
    public bool IsVisible { get => _isVisible; set => SetProperty(ref _isVisible, value); }

    public bool ApplyFilter(string query)
    {
        // Visit every child: Any(predicate) would leave later siblings with stale visibility.
        var childMatches = Children.Where(child => !child.IsPlaceholder)
            .Select(child => child.ApplyFilter(query)).ToArray();
        var match = string.IsNullOrWhiteSpace(query) ||
            DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) || childMatches.Any(value => value);
        IsVisible = match;
        if (!string.IsNullOrWhiteSpace(query) && childMatches.Any(value => value)) IsExpanded = true;
        return match;
    }
}
