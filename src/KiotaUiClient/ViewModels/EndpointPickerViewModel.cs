using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using KiotaUiClient.Core.Application.Models;

namespace KiotaUiClient.ViewModels;

/// <summary>
/// Lets the user tick the API paths to generate and turns the selection into Kiota --include-path and
/// --exclude-path patterns, whichever list is shorter.
/// </summary>
public partial class EndpointPickerViewModel : ViewModelBase
{
    public EndpointPickerViewModel(IReadOnlyList<EndpointNode> tree, IReadOnlyList<string> currentPatterns)
        : this(tree, currentPatterns, [])
    {
    }

    public EndpointPickerViewModel(IReadOnlyList<EndpointNode> tree, IReadOnlyList<string> includePatterns,
        IReadOnlyList<string> excludePatterns)
    {
        foreach (var node in tree)
        {
            Roots.Add(new EndpointNodeViewModel(node, null));
        }

        ApplyExistingPatterns(includePatterns, excludePatterns);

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

        NotifySelectionChanged();
    }

    [RelayCommand]
    private void SelectNone()
    {
        foreach (var root in Roots)
        {
            root.SetSubtree(false);
        }

        NotifySelectionChanged();
    }

    [RelayCommand]
    private void ExpandAll()
    {
        foreach (var node in Roots.SelectMany(r => r.SelfAndDescendants()).Where(n => n.Children.Count > 0))
        {
            node.IsExpanded = true;
        }
    }

    [RelayCommand]
    private void CollapseAll()
    {
        foreach (var node in Roots.SelectMany(r => r.SelfAndDescendants()))
        {
            node.IsExpanded = false;
        }
    }

    public void NotifySelectionChanged()
    {
        OnPropertyChanged(nameof(SelectionSummary));
        OnPropertyChanged(nameof(PatternPreview));
        OnPropertyChanged(nameof(HasSelection));
    }

    /// <summary>False when nothing is ticked: kiota would generate an empty client.</summary>
    public bool HasSelection => Roots.Any(r => r.IsChecked != false);

    /// <summary>The kiota options the current selection turns into, shown under the tree.</summary>
    public string PatternPreview
    {
        get
        {
            if (!HasSelection)
            {
                return "Nothing selected.";
            }

            var selection = BuildSelection();
            if (selection.IncludePaths.Count == 0 && selection.ExcludePaths.Count == 0)
            {
                return "Everything selected: no filter.";
            }

            return string.Join(Environment.NewLine,
                selection.IncludePaths.Select(p => "--include-path " + p)
                    .Concat(selection.ExcludePaths.Select(p => "--exclude-path " + p)));
        }
    }

    /// <summary>
    /// Builds the filter for the current selection: include patterns, or exclude patterns when that list is
    /// shorter (e.g. everything but one branch). Nothing selected at all keeps the include form.
    /// </summary>
    public EndpointSelection BuildSelection()
    {
        var include = BuildIncludePatterns();
        if (include.Count == 0)
        {
            return new EndpointSelection([], []);
        }

        var exclude = BuildExcludePatterns();
        var anythingSelected = Roots.Any(r => r.IsChecked != false);
        return anythingSelected && exclude.Count > 0 && exclude.Count < include.Count
            ? new EndpointSelection([], exclude)
            : new EndpointSelection(include, []);
    }

    /// <summary>Exclude patterns that, starting from everything, leave only the selection.</summary>
    public IReadOnlyList<string> BuildExcludePatterns()
    {
        var patterns = new List<string>();
        foreach (var root in Roots)
        {
            CollectExcluded(root, patterns);
        }

        return patterns;
    }

    private static void CollectExcluded(EndpointNodeViewModel node, List<string> patterns)
    {
        switch (node.IsChecked)
        {
            case false:
                patterns.Add(node.Path);
                if (node.Children.Count > 0)
                {
                    patterns.Add(node.Path + "/**");
                }

                break;
            case null:
                // Partly selected: its own path stays, recurse into the children.
                foreach (var child in node.Children)
                {
                    CollectExcluded(child, patterns);
                }

                break;
        }
    }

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

    /// <summary>
    /// Ticks the tree from the patterns already set (typed, or read from kiota-lock.json), so reopening the
    /// picker for an existing client shows what it was generated with.
    /// </summary>
    private void ApplyExistingPatterns(IReadOnlyList<string> includePatterns, IReadOnlyList<string> excludePatterns)
    {
        var include = includePatterns.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
        var exclude = excludePatterns.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
        if (include.Count == 0 && exclude.Count == 0)
        {
            return;
        }

        var all = Roots.SelectMany(r => r.SelfAndDescendants()).ToList();
        bool IsIncluded(EndpointNodeViewModel n) =>
            (include.Count == 0 || include.Any(p => Matches(p, n.Path))) && !exclude.Any(p => Matches(p, n.Path));

        foreach (var node in all)
        {
            node.SetCheckedSilently(IsIncluded(node));
        }

        // Fix parent states bottom-up (deepest first).
        foreach (var node in all.Where(n => n.Children.Count > 0).OrderByDescending(n => n.Depth))
        {
            var own = IsIncluded(node);
            node.SetCheckedSilently(node.Children.All(c => c.IsChecked == true) && own ? true
                : node.Children.All(c => c.IsChecked == false) && !own ? false
                : null);
        }

        foreach (var node in all.Where(n => n.IsChecked != false))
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

        if (trimmed.EndsWith("/*", StringComparison.Ordinal))
        {
            var prefix = trimmed[..^2];
            return path.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase) &&
                   path.IndexOf('/', prefix.Length + 1) < 0;
        }

        return path.Equals(trimmed.Split('#')[0], StringComparison.OrdinalIgnoreCase);
    }
}
