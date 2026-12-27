using System.Net;
using System.Net.Sockets;
using Xunit;

namespace SandboxRunner.Tests;

/// <summary>Each test starts real commands in the real sandbox, next to a neighbor with a decoy secret.</summary>
public sealed class SandboxTests : IDisposable
{
    private readonly string _root;
    private readonly string _project;
    private readonly string _neighbor;

    public SandboxTests()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "sandbox-exec exists only on macOS");

        // Not in the temporary folder: the sandbox may write there.
        _root = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, $"lab-{Guid.NewGuid():N}")).FullName;
        _project = Directory.CreateDirectory(Path.Combine(_root, "project")).FullName;
        _neighbor = Directory.CreateDirectory(Path.Combine(_root, "neighbor")).FullName;
        File.WriteAllText(Path.Combine(_neighbor, "secret.txt"), "decoy");
    }

    public void Dispose()
    {
        if (_root is not null)
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void TheNeighborsFileIsReadableOnlyWithoutTheSandbox(bool sandboxed, bool readable) =>
        Assert.Equal(readable, Sandbox.Run(_project, sandboxed, "/bin/cat", "../neighbor/secret.txt").Output == "decoy");

    [Fact]
    public void TheNeighborsFolderCannotBeChanged()
    {
        Assert.NotEqual(0, Sandbox.Run(_project, true, "/usr/bin/touch", "../neighbor/new.txt").ExitCode);
        Assert.NotEqual(0, Sandbox.Run(_project, true, "/bin/rm", "../neighbor/secret.txt").ExitCode);
        Assert.Equal(["secret.txt"], Directory.GetFiles(_neighbor).Select(Path.GetFileName));
    }

    [Fact]
    public void TheProjectCanBeChanged() =>
        Assert.Equal(0, Sandbox.Run(_project, true, "/usr/bin/touch", "new.txt").ExitCode);

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("https://1.1.1.1")]
    public void TheNetworkIsClosed(string address) =>
        Assert.NotEqual(0, Sandbox.Run(_project, true, "/usr/bin/curl", "-sS", "-m", "5", address).ExitCode);

    [Fact]
    public void KnownHoleLocalServersAreReachable()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var port = ((IPEndPoint)server.LocalEndpoint).Port;

        Assert.Equal(0, Sandbox.Run(_project, true, "/usr/bin/nc", "-z", "127.0.0.1", $"{port}").ExitCode);
    }

    [Fact]
    public void KnownHoleABuildFileWrittenInsideRunsLaterOutside()
    {
        File.WriteAllText(Path.Combine(_project, "Shop.proj"), """<Project><Import Project="more.targets" Condition="Exists('more.targets')" /><Target Name="Build" /></Project>""");
        const string Targets = """<Project><Target Name="Later" AfterTargets="Build"><WriteLinesToFile File="../neighbor/later.txt" Lines="hi" /></Target></Project>""";

        Assert.Equal(0, Sandbox.Run(_project, true, "/bin/sh", "-c", $"printf '%s' '{Targets.Replace("'", "'\\''", StringComparison.Ordinal)}' > more.targets").ExitCode);
        Assert.False(File.Exists(Path.Combine(_neighbor, "later.txt")));

        Sandbox.Run(_project, false, "dotnet", "build", "Shop.proj", "--no-restore");
        Assert.True(File.Exists(Path.Combine(_neighbor, "later.txt")));
    }
}
