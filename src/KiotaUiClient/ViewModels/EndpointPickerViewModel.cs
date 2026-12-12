using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using KiotaUiClient.Core.Application.Models;

namespace KiotaUiClient.ViewModels;

/// <summary>
/// Lets the user tick the API paths to generate and turns the selection into Kiota --include-path patterns.
/// </summary>
public partial class EndpointPickerViewModel : ViewModelBase
{
    public EndpointPickerViewModel(IReadOnlyList<EndpointNode> tree, IReadOnlyList<string> currentPatterns)
    {
        foreach (var node in tree)
        {
            Roots.Add(new EndpointNodeViewModel(node, null));
        }

        ApplyExistingPatterns(currentPatterns);

        foreach (var node in Roots.SelectMany(r => r.SelfAndDescendants()))
        {
            node.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(EndpointNodeViewModel.IsChecked))
                {
                    NotifySelectionChanged();
                }
            };
        }
    }

    public ObservableCollection<EndpointNodeViewModel> Roots { get; } = [];

    [ObservableProperty]
    private string _filterText = string.Empty;

    public string SelectionSummary
    {
        get
        {
            var all = Roots.SelectMany(r => r.SelfAndDescendants()).ToList();
            var selected = all.Count(n => n.IsChecked == true);
            return $"{selected} of {all.Count} paths selected";
        }
    }

    partial void OnFilterTextChanged(string value)
    {
        foreach (var root in Roots)
        {
            root.ApplyFilter(value);
        }
    }

    [RelayCommand]
    private void SelectAll()
    {
        foreach (var root in Roots)
        {
            root.SetSubtree(true);
        }

        OnPropertyChanged(nameof(SelectionSummary));
    }

    [RelayCommand]
    private void SelectNone()
    {
        foreach (var root in Roots)
        {
            root.SetSubtree(false);
        }

        OnPropertyChanged(nameof(SelectionSummary));
    }

    public void NotifySelectionChanged() => OnPropertyChanged(nameof(SelectionSummary));

    /// <summary>
    /// Builds the include patterns for the current selection. Everything selected means no filter.
    /// A fully selected subtree becomes "/path" and "/path/**"; a partly selected node keeps its own
    /// "/path" and recurses into its children.
    /// </summary>
    public IReadOnlyList<string> BuildIncludePatterns()
    {
        if (Roots.All(r => r.IsChecked == true))
        {
            return [];
        }

        var patterns = new List<string>();
        foreach (var root in Roots)
        {
            Collect(root, patterns);
        }

        return patterns;
    }

    private static void Collect(EndpointNodeViewModel node, List<string> patterns)
    {
        switch (node.IsChecked)
        {
            case true:
                patterns.Add(node.Path);
                if (node.Children.Count > 0)
                {
                    patterns.Add(node.Path + "/**");
                }

                break;
            case null:
                // Partly selected: keep the node's own path and recurse into the selected children.
                patterns.Add(node.Path);
                foreach (var child in node.Children)
                {
                    Collect(child, patterns);
                }

                break;
        }
    }

    private void ApplyExistingPatterns(IReadOnlyList<string> patterns)
    {
        if (patterns.Count == 0)
        {
            return;
        }

        foreach (var root in Roots)
        {
            root.SetSubtree(false);
        }

        foreach (var node in Roots.SelectMany(r => r.SelfAndDescendants()))
        {
            if (patterns.Any(p => Matches(p, node.Path)))
            {
                node.SetSubtree(true);
            }
        }

        // Fix parent states bottom-up.
        foreach (var leaf in Roots.SelectMany(r => r.SelfAndDescendants()).Where(n => n.Children.Count == 0))
        {
            leaf.Parent?.RefreshFromChildren(allowCleared: true);
        }

        foreach (var node in Roots.SelectMany(r => r.SelfAndDescendants()).Where(n => n.IsChecked != false))
        {
            for (var parent = node.Parent; parent is not null; parent = parent.Parent)
            {
                parent.IsExpanded = true;
            }
        }
    }

    private static bool Matches(string pattern, string path)
    {
        var trimmed = pattern.Trim();
        if (trimmed.EndsWith("/**", StringComparison.Ordinal))
        {
            var prefix = trimmed[..^3];
            return path.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
                   path.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase);
        }

        return path.Equals(trimmed.Split('#')[0], StringComparison.OrdinalIgnoreCase);
    }
}
