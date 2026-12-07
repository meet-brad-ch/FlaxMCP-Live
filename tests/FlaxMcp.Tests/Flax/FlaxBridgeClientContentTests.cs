using FlaxMcp.Flax;
using Xunit;

namespace FlaxMcp.Tests.Flax;

/// <summary>Tests of the import requests of <see cref="FlaxBridgeClient"/>, against a fake bridge.</summary>
public sealed class FlaxBridgeClientContentTests : IDisposable
{
    /// <summary>The temp folders and the handshake file of the test.</summary>
    private readonly FakeBridgeSession _session = new();

    /// <summary>Deletes the test's temp folders.</summary>
    public void Dispose()
    {
        _session.Dispose();
    }

    /// <summary>An import sends the files and the folder and reads the job.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task ImportAssetsAsync_SendsTheFilesAndReadsTheJob()
    {
        string pipeName = FakeBridgeSession.NewPipeName();
        _session.WriteHandshake(pipeName);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Task serverTask = FakeBridgeServer.ServeResponseAsync(
            pipeName,
            "{\"id\":1,\"result\":{\"jobId\":\"job1\",\"files\":[\"C:\\\\In\\\\a.png\"]}}",
            cancellationToken,
            "import_assets",
            "\"files\":[\"C:/In/a.png\"],\"folder\":\"Textures\""
        );
        FlaxBridgeClient client = _session.CreateClient();

        FlaxImportJob job = await client.ImportAssetsAsync(["C:/In/a.png"], "Textures", null, cancellationToken);
        await serverTask;

        Assert.Equal("job1", job.JobId);
        Assert.Single(job.Files);
    }

    /// <summary>A status reads the pending files and each file's result.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task ImportStatusAsync_ReadsEachFile()
    {
        string pipeName = FakeBridgeSession.NewPipeName();
        _session.WriteHandshake(pipeName);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Task serverTask = FakeBridgeServer.ServeResponseAsync(
            pipeName,
            "{\"id\":1,\"result\":{\"jobId\":\"job1\",\"done\":false,\"pending\":[\"C:/In/b.png\"]," +
            "\"results\":[{\"source\":\"C:/In/a.png\",\"asset\":\"C:/Game/Content/Textures/a.flax\",\"failed\":false}]}}",
            cancellationToken,
            "import_status",
            "\"jobId\":\"job1\""
        );
        FlaxBridgeClient client = _session.CreateClient();

        FlaxImportStatus status = await client.GetImportStatusAsync("job1", cancellationToken);
        await serverTask;

        Assert.False(status.Done);
        Assert.Equal(["C:/In/b.png"], status.Pending);
        Assert.Equal("C:/Game/Content/Textures/a.flax", status.Results[0].Asset);
        Assert.False(status.Results[0].Failed);
    }
}
