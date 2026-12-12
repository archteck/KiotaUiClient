using KiotaUiClient.Core.Application.Models;
using KiotaUiClient.Infrastructure.Services;
using KiotaUiClient.ViewModels;

using Xunit;

namespace KiotaUiClient.Tests;

public sealed class EndpointPickerTests
{
    private const string ShowOutput = """
        warn: something unrelated
        /
         ├─pets
         │  └─{id}
         │     └─toys
         ├─stores
         │  └─{storeId}
         │     └─orders
         └─admin
            └─users

        Hint: use the --include-path and --exclude-path options with glob patterns to filter the paths displayed.
        """;

    [Fact]
    public void ParserBuildsTreeWithFullPaths()
    {
        var roots = KiotaShowParser.Parse(ShowOutput);

        Assert.Equal(["pets", "stores", "admin"], roots.Select(r => r.Name));
        var toys = roots[0].Children[0].Children[0];
        Assert.Equal("/pets/{id}/toys", toys.Path);
        Assert.Equal("/admin/users", roots[2].Children[0].Path);
    }

    [Fact]
    public void ParserReturnsEmptyWithoutTree()
    {
        Assert.Empty(KiotaShowParser.Parse("error: could not load"));
        Assert.Empty(KiotaShowParser.Parse(""));
    }

    private static EndpointPickerViewModel CreatePicker(params string[] current)
        => new(KiotaShowParser.Parse(ShowOutput), current);

    [Fact]
    public void EverythingSelectedMeansNoFilter()
    {
        Assert.Empty(CreatePicker().BuildIncludePatterns());
    }

    [Fact]
    public void UncheckingRootExcludesIt()
    {
        var picker = CreatePicker();
        picker.Roots[2].IsChecked = false;

        Assert.Equal(["/pets", "/pets/**", "/stores", "/stores/**"], picker.BuildIncludePatterns());
    }

    [Fact]
    public void UncheckingLeafKeepsParents()
    {
        var picker = CreatePicker();
        var toys = picker.Roots[0].Children[0].Children[0];
        toys.IsChecked = false;

        Assert.Null(picker.Roots[0].IsChecked);
        Assert.Equal(["/pets", "/pets/{id}", "/stores", "/stores/**", "/admin", "/admin/**"], picker.BuildIncludePatterns());
    }

    [Fact]
    public void SelectNoneThenOneRoot()
    {
        var picker = CreatePicker();
        picker.SelectNoneCommand.Execute(null);
        picker.Roots[1].IsChecked = true;

        Assert.Equal(["/stores", "/stores/**"], picker.BuildIncludePatterns());
        Assert.Equal("3 of 8 paths selected", picker.SelectionSummary);
    }

    [Fact]
    public void ExistingPatternsRestoreSelection()
    {
        var picker = CreatePicker("/stores/**");

        Assert.Equal(true, picker.Roots[1].IsChecked);
        Assert.Equal(false, picker.Roots[0].IsChecked);
        Assert.Equal(["/stores", "/stores/**"], picker.BuildIncludePatterns());
    }

    [Fact]
    public void FilterHidesNonMatchingBranches()
    {
        var picker = CreatePicker();
        picker.FilterText = "orders";

        Assert.False(picker.Roots[0].IsVisible);
        Assert.True(picker.Roots[1].IsVisible);
        Assert.True(picker.Roots[1].IsExpanded);
    }

    [Fact]
    public void ParsedNodesCanBeBuiltByHand()
    {
        var node = new EndpointNode("a", "/a");
        node.Children.Add(new EndpointNode("b", "/a/b"));
        var picker = new EndpointPickerViewModel([node], []);
        picker.Roots[0].Children[0].IsChecked = false;

        Assert.Equal(["/a"], picker.BuildIncludePatterns());
    }
}
