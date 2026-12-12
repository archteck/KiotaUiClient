using KiotaUiClient.Core.Application.Interfaces;
using KiotaUiClient.Infrastructure.Services;

using Microsoft.Extensions.Logging.Abstractions;

using Xunit;

namespace KiotaUiClient.Tests;

public sealed class KiotaServiceTests
{
    [Fact]
    public async Task GenerateClientReturnsFailureForInvalidLanguage()
    {
        var runner = new FakeProcessRunner();
        var service = new KiotaService(NullLogger<KiotaService>.Instance, runner);

        var result = await service.GenerateClient("https://example.com/openapi.json", "My.Namespace", "MyClient", "NotALanguage", "", "/tmp", clean: false, ct: TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal("Invalid language.", result.Message);
        Assert.Empty(runner.Calls);
    }

    [Fact]
    public async Task GenerateClientReturnsSuccessWhenRunnerSucceeds()
    {
        var runner = new FakeProcessRunner();
        runner.Responses.Enqueue(new ProcessExecutionResult(0, "Microsoft.OpenApi.Kiota", ""));
        runner.Responses.Enqueue(new ProcessExecutionResult(0, "Client generated successfully\n", ""));

        var service = new KiotaService(NullLogger<KiotaService>.Instance, runner);

        var result = await service.GenerateClient("https://example.com/openapi.json", "My.Namespace", "MyClient", "C#", "Public", "/tmp/out", clean: false, ct: TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("Client generated successfully", result.Message);
        Assert.Equal(2, runner.Calls.Count);
        Assert.Equal("dotnet", runner.Calls[0].File);
        Assert.Equal("kiota", runner.Calls[1].File);
    }

    [Fact]
    public async Task GenerateClientReturnsFailureWhenKiotaCommandFails()
    {
        var runner = new FakeProcessRunner();
        runner.Responses.Enqueue(new ProcessExecutionResult(0, "Microsoft.OpenApi.Kiota", ""));
        runner.Responses.Enqueue(new ProcessExecutionResult(2, "", "invalid input"));

        var service = new KiotaService(NullLogger<KiotaService>.Instance, runner);

        var result = await service.GenerateClient("https://example.com/openapi.json", "My.Namespace", "MyClient", "C#", "Public", "/tmp/out", clean: false, ct: TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Contains("Command 'kiota", result.Message);
        Assert.Equal("invalid input", result.Details);
        Assert.Equal(2, result.ExitCode);
    }

    [Fact]
    public async Task GenerateClientThrowsWhenOperationCanceled()
    {
        var runner = new FakeProcessRunner();
        runner.Responses.Enqueue(new ProcessExecutionResult(0, "Microsoft.OpenApi.Kiota", ""));
        runner.Responses.Enqueue(new OperationCanceledException());

        var service = new KiotaService(NullLogger<KiotaService>.Instance, runner);

        await Assert.ThrowsAsync<OperationCanceledException>(() => service.GenerateClient("https://example.com/openapi.json", "My.Namespace", "MyClient", "C#", "Public", "/tmp/out", clean: false, ct: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GenerateClientReturnsFailureWhenToolInstallFails()
    {
        var runner = new FakeProcessRunner();
        runner.Responses.Enqueue(new ProcessExecutionResult(0, "some-other-tool", ""));
        runner.Responses.Enqueue(new ProcessExecutionResult(1, "", "install denied"));

        var service = new KiotaService(NullLogger<KiotaService>.Instance, runner);

        var result = await service.GenerateClient("https://example.com/openapi.json", "My.Namespace", "MyClient", "C#", "Public", "/tmp/out", clean: false, ct: TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal("Failed to generate client.", result.Message);
        Assert.Contains("Command 'dotnet tool install --global Microsoft.OpenApi.Kiota' failed.", result.Details);
    }

    [Theory]
    [InlineData("Dart", "dart")]
    [InlineData("HTTP", "http")]
    [InlineData("PHP", "php")]
    public async Task GenerateClientMapsLanguageToKiotaValue(string language, string expected)
    {
        var runner = new FakeProcessRunner();
        runner.Responses.Enqueue(new ProcessExecutionResult(0, "Microsoft.OpenApi.Kiota", ""));
        runner.Responses.Enqueue(new ProcessExecutionResult(0, "ok", ""));

        var service = new KiotaService(NullLogger<KiotaService>.Instance, runner);

        var result = await service.GenerateClient("https://example.com/openapi.json", "My.Namespace", "MyClient", language, "", "/tmp/out", clean: false, ct: TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var args = runner.Calls[1].Args;
        Assert.Equal(expected, args[Array.IndexOf(args, "-l") + 1]);
    }

    [Theory]
    [InlineData("Shell")]
    [InlineData("Swift")]
    public async Task GenerateClientRejectsLanguagesRemovedFromKiota(string language)
    {
        var runner = new FakeProcessRunner();
        var service = new KiotaService(NullLogger<KiotaService>.Instance, runner);

        var result = await service.GenerateClient("https://example.com/openapi.json", "My.Namespace", "MyClient", language, "", "/tmp/out", clean: false, ct: TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal("Invalid language.", result.Message);
        Assert.Empty(runner.Calls);
    }

    [Fact]
    public async Task RefreshFromLockUsesProvidedAccessModifierOverLockFile()
    {
        var dir = CreateLockDirectory("""{"descriptionLocation":"https://example.com/openapi.json","clientNamespaceName":"My.Ns","clientClassName":"MyClient","language":"CSharp","typeAccessModifier":"Public"}""");
        try
        {
            var runner = new FakeProcessRunner();
            runner.Responses.Enqueue(new ProcessExecutionResult(0, "Microsoft.OpenApi.Kiota", ""));
            runner.Responses.Enqueue(new ProcessExecutionResult(0, "ok", ""));
            var service = new KiotaService(NullLogger<KiotaService>.Instance, runner);

            var result = await service.RefreshFromLock(dir, "", "Internal", TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            var args = runner.Calls[1].Args;
            Assert.Equal("csharp", args[Array.IndexOf(args, "-l") + 1]);
            Assert.Equal("Internal", args[Array.IndexOf(args, "--tam") + 1]);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task RefreshFromLockFallsBackToLockFileAccessModifier()
    {
        var dir = CreateLockDirectory("""{"descriptionLocation":"https://example.com/openapi.json","clientNamespaceName":"My.Ns","clientClassName":"MyClient","language":"CSharp","typeAccessModifier":"Internal"}""");
        try
        {
            var runner = new FakeProcessRunner();
            runner.Responses.Enqueue(new ProcessExecutionResult(0, "Microsoft.OpenApi.Kiota", ""));
            runner.Responses.Enqueue(new ProcessExecutionResult(0, "ok", ""));
            var service = new KiotaService(NullLogger<KiotaService>.Instance, runner);

            var result = await service.RefreshFromLock(dir, "", "", TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            var args = runner.Calls[1].Args;
            Assert.Equal("Internal", args[Array.IndexOf(args, "--tam") + 1]);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task RefreshFromLockRejectsInvalidAccessModifierForCSharp()
    {
        var dir = CreateLockDirectory("""{"descriptionLocation":"https://example.com/openapi.json","clientNamespaceName":"My.Ns","clientClassName":"MyClient","language":"CSharp","typeAccessModifier":"Public"}""");
        try
        {
            var runner = new FakeProcessRunner();
            var service = new KiotaService(NullLogger<KiotaService>.Instance, runner);

            var result = await service.RefreshFromLock(dir, "C#", "Private", TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
            Assert.Equal("Invalid access modifier.", result.Message);
            Assert.Empty(runner.Calls);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task GenerateClientAddsIncludeAndExcludePaths()
    {
        var runner = new FakeProcessRunner();
        runner.Responses.Enqueue(new ProcessExecutionResult(0, "Microsoft.OpenApi.Kiota", ""));
        runner.Responses.Enqueue(new ProcessExecutionResult(0, "ok", ""));
        var service = new KiotaService(NullLogger<KiotaService>.Instance, runner);

        await service.GenerateClient("https://example.com/openapi.json", "My.Ns", "MyClient", "Go", "", "/tmp/out",
            clean: false, ["/pets/**", " "], ["/admin/**"], TestContext.Current.CancellationToken);

        var args = runner.Calls[1].Args;
        Assert.Equal("/pets/**", args[Array.IndexOf(args, "--include-path") + 1]);
        Assert.Equal("/admin/**", args[Array.IndexOf(args, "--exclude-path") + 1]);
        Assert.Single(args, a => a == "--include-path");
        Assert.DoesNotContain("--tam", args);
    }

    [Fact]
    public async Task RefreshFromLockKeepsLockPatterns()
    {
        var dir = CreateLockDirectory("""{"descriptionLocation":"https://example.com/openapi.json","clientNamespaceName":"My.Ns","clientClassName":"MyClient","language":"Go","includePatterns":["/pets/**"],"excludePatterns":[]}""");
        try
        {
            var runner = new FakeProcessRunner();
            var service = new KiotaService(NullLogger<KiotaService>.Instance, runner);

            var result = await service.RefreshFromLock(dir, "", "", TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            var args = runner.Calls[^1].Args;
            Assert.Equal("/pets/**", args[Array.IndexOf(args, "--include-path") + 1]);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task ReadLockAsyncReturnsNullForMissingOrInvalidFile()
    {
        var service = new KiotaService(NullLogger<KiotaService>.Instance, new FakeProcessRunner());
        var dir = CreateLockDirectory("not json");
        try
        {
            Assert.Null(await service.ReadLockAsync(dir, TestContext.Current.CancellationToken));
            Assert.Null(await service.ReadLockAsync(Path.Combine(dir, "missing"), TestContext.Current.CancellationToken));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Theory]
    [InlineData("CSharp", "C#")]
    [InlineData("TypeScript", "TypeScript")]
    [InlineData("Shell", null)]
    public void GetLanguageLabelMapsLockValues(string lockValue, string? expected)
    {
        var service = new KiotaService(NullLogger<KiotaService>.Instance, new FakeProcessRunner());

        Assert.Equal(expected, service.GetLanguageLabel(lockValue));
    }

    [Fact]
    public void CommandPreviewQuotesArgumentsAndUsesPlaceholders()
    {
        var service = new KiotaService(NullLogger<KiotaService>.Instance, new FakeProcessRunner());

        var preview = service.BuildGenerateCommandPreview("", "My.Ns", "MyClient", "C#", "Internal", "/tmp/my out",
            ["/pets/{id}"]);

        Assert.StartsWith("kiota generate -d <openapi> -n My.Ns", preview, StringComparison.Ordinal);
        Assert.Contains("--tam Internal", preview, StringComparison.Ordinal);
        Assert.Contains("--include-path", preview, StringComparison.Ordinal);
        Assert.Contains("my out", preview, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetKiotaVersionStripsBuildMetadata()
    {
        var runner = new FakeProcessRunner();
        runner.Responses.Enqueue(new ProcessExecutionResult(0, "1.29.0+abc123\n", ""));
        var service = new KiotaService(NullLogger<KiotaService>.Instance, runner);

        Assert.Equal("1.29.0", await service.GetKiotaVersionAsync(TestContext.Current.CancellationToken));
    }

    private static string CreateLockDirectory(string lockJson)
    {
        var dir = Path.Combine(Path.GetTempPath(), "kiotaui-tests-" + Path.GetRandomFileName());
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "kiota-lock.json"), lockJson);
        return dir;
    }

    private sealed class FakeProcessRunner : IProcessRunner
    {
        public Queue<object> Responses { get; } = new();
        public List<ProcessCall> Calls { get; } = new();

        public Task<ProcessExecutionResult> ExecuteAsync(string file, CancellationToken ct = default, params string[] args)
        {
            Calls.Add(new ProcessCall(file, args));

            if (Responses.Count == 0)
            {
                return Task.FromResult(new ProcessExecutionResult(0, string.Empty, string.Empty));
            }

            var next = Responses.Dequeue();
            if (next is Exception ex)
            {
                return Task.FromException<ProcessExecutionResult>(ex);
            }

            return Task.FromResult((ProcessExecutionResult)next);
        }
    }

    private sealed record ProcessCall(string File, string[] Args);
}
