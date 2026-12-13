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

    [Theory]
    [InlineData("├─", "│", "└─")]          // correct UTF-8
    [InlineData("ÃÄ", "³", "ÀÄ")]          // OEM 850 bytes read as Windows-1252
    [InlineData("??", "?", "??")]          // box characters lost by an ANSI code page
    [InlineData("��", "�", "��")]          // invalid bytes replaced
    [InlineData("â”œâ”€", "â”‚", "â””â”€")] // UTF-8 bytes read as Windows-1252
    [InlineData("+-", "|", "\\-")]        // ASCII tree
    public void ParserIgnoresHowTheTreeIsDrawn(string tee, string bar, string corner)
    {
        var output = $"/\n {tee}api\n {bar}  {tee}pets\n {bar}  {bar}  {corner}{{id}}\n {bar}  {corner}stores\n {corner}health\n\nHint: x";

        var roots = KiotaShowParser.Parse(output);

        Assert.Equal(["api", "health"], roots.Select(r => r.Name));
        Assert.Equal(["/api/pets", "/api/stores"], roots[0].Children.Select(c => c.Path));
        Assert.Equal("/api/pets/{id}", roots[0].Children[0].Children[0].Path);
    }

    [Fact]
    public void DecoderReadsUtf8AndOemOutput()
    {
        var utf8 = System.Text.Encoding.UTF8.GetBytes(" ├─api");
        Assert.Equal(" ├─api", ConsoleOutputDecoder.Decode(utf8));

        // " ├─api" in code page 437/850.
        byte[] oem = [0x20, 0xC3, 0xC4, (byte)'a', (byte)'p', (byte)'i'];
        Assert.Equal(" ├─api", ConsoleOutputDecoder.Decode(oem));

        var asRead = ConsoleOutputDecoder.ByteEncoding.GetString(oem);
        Assert.Equal(" ├─api", ConsoleOutputDecoder.Decode(asRead));
    }

    [Fact]
    public void SelectionUsesExcludesWhenShorter()
    {
        var picker = CreatePicker();
        picker.Roots[2].IsChecked = false;

        var selection = picker.BuildSelection();

        Assert.Empty(selection.IncludePaths);
        Assert.Equal(["/admin", "/admin/**"], selection.ExcludePaths);
        Assert.Contains("--exclude-path /admin/**", picker.PatternPreview);
    }

    [Fact]
    public void SelectionUsesIncludesWhenShorter()
    {
        var picker = CreatePicker();
        picker.SelectNoneCommand.Execute(null);
        picker.Roots[1].IsChecked = true;

        var selection = picker.BuildSelection();

        Assert.Equal(["/stores", "/stores/**"], selection.IncludePaths);
        Assert.Empty(selection.ExcludePaths);
    }

    [Fact]
    public void EverythingSelectedHasNoFilterAndNothingSelectedCannotBeUsed()
    {
        var picker = CreatePicker();
        Assert.Empty(picker.BuildSelection().IncludePaths);
        Assert.True(picker.HasSelection);

        picker.SelectNoneCommand.Execute(null);
        Assert.False(picker.HasSelection);
    }

    [Fact]
    public void ExistingExcludePatternsRestoreSelection()
    {
        // As read back from kiota-lock.json after a refresh.
        var picker = new EndpointPickerViewModel(KiotaShowParser.Parse(ShowOutput), [], ["/admin", "/admin/**", "/pets/{id}/toys"]);

        Assert.Equal(false, picker.Roots[2].IsChecked);
        Assert.Null(picker.Roots[0].IsChecked);
        Assert.Equal(true, picker.Roots[1].IsChecked);
        Assert.Equal(["/pets/{id}/toys", "/admin", "/admin/**"], picker.BuildSelection().ExcludePaths);
    }

    [Fact]
    public void IncludeAndExcludeTogetherRestoreSelection()
    {
        var picker = new EndpointPickerViewModel(KiotaShowParser.Parse(ShowOutput), ["/stores/**"], ["/stores/{storeId}/orders"]);

        Assert.Equal(false, picker.Roots[0].IsChecked);
        Assert.Null(picker.Roots[1].IsChecked);
        Assert.Equal(false, picker.Roots[1].Children[0].Children[0].IsChecked);
        Assert.Equal(["/stores", "/stores/{storeId}"], picker.BuildIncludePatterns());
    }
}
