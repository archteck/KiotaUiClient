using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;

using KiotaUiClient.Core.Application.Models;

namespace KiotaUiClient.ViewModels;

/// <summary>A path segment in the endpoint picker; checking a node checks its whole subtree.</summary>
public partial class EndpointNodeViewModel : ViewModelBase
{
    private bool _updating;

    public EndpointNodeViewModel(EndpointNode node, EndpointNodeViewModel? parent)
    {
        Name = node.Name;
        Path = node.Path;
        Parent = parent;
        foreach (var child in node.Children)
        {
            Children.Add(new EndpointNodeViewModel(child, this));
        }
    }

    public string Name { get; }
    public string Path { get; }
    public EndpointNodeViewModel? Parent { get; }
    /// <summary>Number of paths under this one, shown next to the name; empty for a leaf.</summary>
    public string DescendantCountText
    {
        get
        {
            var count = SelfAndDescendants().Count() - 1;
            return count == 0 ? string.Empty : $"{count}";
        }
    }

    public bool IsParameter => Name.StartsWith('{');

    public int Depth => Parent is null ? 0 : Parent.Depth + 1;
    public ObservableCollection<EndpointNodeViewModel> Children { get; } = [];

    [ObservableProperty]
    private bool? _isChecked = true;

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private bool _isVisible = true;

    partial void OnIsCheckedChanged(bool? value)
    {
        if (_updating)
        {
            return;
        }

        // A click on an indeterminate box selects everything below it.
        var target = value ?? true;
        if (value is null)
        {
            SetCheckedSilently(target);
        }

        foreach (var child in Children)
        {
            child.SetSubtree(target);
        }

        Parent?.RefreshFromChildren();
    }

    internal void SetCheckedSilently(bool? value)
    {
        _updating = true;
        try
        {
            IsChecked = value;
        }
        finally
        {
            _updating = false;
        }
    }

    internal void SetSubtree(bool value)
    {
        SetCheckedSilently(value);
        foreach (var child in Children)
        {
            child.SetSubtree(value);
        }
    }

    /// <summary>
    /// Updates this node from its children. After a click, a parent is never fully cleared by its
    /// children: it stays partial so its own path is kept until the user clears the parent itself.
    /// </summary>
    internal void RefreshFromChildren(bool allowCleared = false)
    {
        if (Children.Count == 0)
        {
            return;
        }

        bool? state = Children.All(c => c.IsChecked == true) ? true
            : allowCleared && Children.All(c => c.IsChecked == false) ? false
            : null;

        SetCheckedSilently(state);
        Parent?.RefreshFromChildren(allowCleared);
    }

    /// <summary>Shows the node when it or a descendant matches the filter; returns whether it is visible.</summary>
    internal bool ApplyFilter(string filter)
    {
        var childVisible = false;
        foreach (var child in Children)
        {
            childVisible |= child.ApplyFilter(filter);
        }

        var matches = string.IsNullOrWhiteSpace(filter) ||
                      Path.Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase);
        IsVisible = matches || childVisible;
        if (!string.IsNullOrWhiteSpace(filter) && childVisible)
        {
            IsExpanded = true;
        }

        return IsVisible;
    }

    internal IEnumerable<EndpointNodeViewModel> SelfAndDescendants()
    {
        yield return this;
        foreach (var descendant in Children.SelectMany(c => c.SelfAndDescendants()))
        {
            yield return descendant;
        }
    }
}
