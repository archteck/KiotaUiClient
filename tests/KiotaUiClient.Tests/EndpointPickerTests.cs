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
    public void ParserKeepsNamesAsLongAsTheIndentation()
    {
        // Under a single root every line starts with four spaces; a four-letter name such as "tags" used to
        // look like a line with no name and cut the tree there, losing every path after it.
        var output = """
            /
             └─api
                ├─books
                │  ├─tags
                │  └─{bookId}
                │     └─isbn
                ├─authors
                │  ├─a
                │  │  └─bios
                │  └─{authorId}
                └─orders
                   └─list
            """;

        var roots = KiotaShowParser.Parse(output);

        var api = Assert.Single(roots);
        Assert.Equal(["books", "authors", "orders"], api.Children.Select(c => c.Name));
        Assert.Equal(["/api/books/tags", "/api/books/{bookId}"], api.Children[0].Children.Select(c => c.Path));
        Assert.Equal("/api/books/{bookId}/isbn", api.Children[0].Children[1].Children[0].Path);
        Assert.Equal("/api/authors/a/bios", api.Children[1].Children[0].Children[0].Path);
        Assert.Equal("/api/orders/list", api.Children[2].Children[0].Path);
    }

    [Fact]
    public void ParserKeepsNamesThatStartWithDrawingCharacters()
    {
        const string output = "/\n └─api\n    ├─-beta\n    │  └─évents\n    └─?x";

        var api = Assert.Single(KiotaShowParser.Parse(output));

        Assert.Equal(["/api/-beta", "/api/?x"], api.Children.Select(c => c.Path));
        Assert.Equal("/api/-beta/évents", api.Children[0].Children[0].Path);
    }

    [Fact]
    public void ParserReadsALargeDeepTree()
    {
        // A synthetic bookstore API with hundreds of paths, names of every length and five levels deep.
        var paths = new List<string>();
        foreach (var area in new[] { "catalog", "stock-levels", "shop", "x" })
        {
            for (var a = 1; a <= 6; a++)
            {
                var level1 = $"/api/{area}/{new string('s', a)}";
                paths.Add(level1);
                for (var b = 1; b <= 4; b++)
                {
                    var level2 = $"{level1}/{{id{b}}}";
                    paths.Add(level2);
                    for (var c = 1; c <= 3; c++)
                    {
                        paths.Add($"{level2}/{new string('t', c + 2)}");
                    }
                }
            }
        }

        var api = Assert.Single(KiotaShowParser.Parse(RenderShowTree(paths)));

        // Every path and every prefix of it must come back, in the order kiota printed them.
        var expected = paths
            .SelectMany(p => Enumerable.Range(1, p.Count(ch => ch == '/')).Select(n => string.Join('/', p.Split('/')[..(n + 1)])))
            .Distinct()
            .ToList();
        Assert.Equal(expected, Flatten(api).Select(n => n.Path));
    }

    private static IEnumerable<EndpointNode> Flatten(EndpointNode node) =>
        new[] { node }.Concat(node.Children.SelectMany(Flatten));

    /// <summary>Draws paths the way <c>kiota show</c> does.</summary>
    private static string RenderShowTree(IEnumerable<string> paths)
    {
        var root = new EndpointNode(string.Empty, string.Empty);
        foreach (var path in paths)
        {
            var node = root;
            foreach (var segment in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                var child = node.Children.FirstOrDefault(c => c.Name == segment);
                if (child is null)
                {
                    child = new EndpointNode(segment, node.Path + "/" + segment);
                    node.Children.Add(child);
                }

                node = child;
            }
        }

        var builder = new System.Text.StringBuilder("/\n");
        Render(root, " ");
        builder.Append("\nHint: use the --include-path option.\n");
        return builder.ToString();

        void Render(EndpointNode node, string indent)
        {
            for (var i = 0; i < node.Children.Count; i++)
            {
                var last = i == node.Children.Count - 1;
                builder.Append(indent).Append(last ? "└─" : "├─").Append(node.Children[i].Name).Append('\n');
                Render(node.Children[i], indent + (last ? "   " : "│  "));
            }
        }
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
