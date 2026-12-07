using FlaxMcp.Flax;
using Xunit;

namespace FlaxMcp.Tests.Flax;

/// <summary>Tests of the editor control requests of <see cref="FlaxBridgeClient"/>, against a fake bridge.</summary>
public sealed class FlaxBridgeClientControlTests : IDisposable
{
    /// <summary>The temp folders and the handshake file of the test.</summary>
    private readonly FakeBridgeSession _session = new();

    /// <summary>Deletes the test's temp folders.</summary>
    public void Dispose()
    {
        _session.Dispose();
    }

    /// <summary>An undo and a redo send their own methods and read the history after each.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task UndoAndRedo_SendTheirMethods()
    {
        string pipeName = FakeBridgeSession.NewPipeName();
        _session.WriteHandshake(pipeName);
        Task serverTask = FakeBridgeServer.ServeSequenceAsync(
            pipeName,
            TestContext.Current.CancellationToken,
            new FakeBridgeStep("undo", "{\"id\":1,\"result\":{\"action\":\"Move\",\"undoCount\":2,\"redoCount\":1,\"nextUndo\":\"Create\",\"nextRedo\":\"Move\"}}"),
            new FakeBridgeStep("redo", "{\"id\":2,\"result\":{\"action\":\"Move\",\"undoCount\":3,\"redoCount\":0,\"nextUndo\":\"Move\",\"nextRedo\":null}}")
        );
        FlaxBridgeClient client = _session.CreateClient();

        FlaxUndoResult undone = await client.UndoAsync(TestContext.Current.CancellationToken);
        FlaxUndoResult redone = await client.RedoAsync(TestContext.Current.CancellationToken);
        await serverTask;

        Assert.Equal("Move", undone.Action);
        Assert.Equal(1, undone.RedoCount);
        Assert.Equal(3, redone.UndoCount);
        Assert.Null(redone.NextRedo);
    }

    /// <summary>A viewport move sends the position with its full precision and reads the new view.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task SetViewportAsync_SendsTheViewAndReadsIt()
    {
        string pipeName = FakeBridgeSession.NewPipeName();
        _session.WriteHandshake(pipeName);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Task serverTask = FakeBridgeServer.ServeResponseAsync(
            pipeName,
            "{\"id\":1,\"result\":{\"position\":{\"x\":5000000.123,\"y\":200,\"z\":-300},\"yaw\":30,\"pitch\":-10," +
            "\"direction\":{\"x\":0.49,\"y\":-0.17,\"z\":0.85},\"fieldOfView\":60}}",
            cancellationToken,
            "set_viewport",
            "\"position\":{\"x\":5000000.123,\"y\":200,\"z\":-300},\"yaw\":30,\"pitch\":-10"
        );
        FlaxBridgeClient client = _session.CreateClient();

        FlaxViewport view = await client.SetViewportAsync(new FlaxVector3(5_000_000.123, 200, -300), 30, -10, cancellationToken);
        await serverTask;

        Assert.Equal(5_000_000.123, view.Position.X);
        Assert.Equal(-10, view.Pitch);
        Assert.Equal(60, view.FieldOfView);
    }

    /// <summary>A window list reads each window's title, type and states.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task ListWindowsAsync_ReadsTheWindows()
    {
        string pipeName = FakeBridgeSession.NewPipeName();
        _session.WriteHandshake(pipeName);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Task serverTask = FakeBridgeServer.ServeResponseAsync(
            pipeName,
            "{\"id\":1,\"result\":{\"windows\":[{\"title\":\"Scene\",\"type\":\"EditGameWindow\",\"isSelected\":true,\"isHidden\":false,\"isDocked\":true}," +
            "{\"title\":\"Game\",\"type\":\"GameWindow\",\"isSelected\":false,\"isHidden\":false,\"isDocked\":true}]}}",
            cancellationToken,
            "windows"
        );
        FlaxBridgeClient client = _session.CreateClient();

        FlaxEditorWindows windows = await client.ListWindowsAsync(cancellationToken);
        await serverTask;

        Assert.Equal(2, windows.Windows.Count);
        Assert.Equal("GameWindow", windows.Windows[1].Type);
        Assert.False(windows.Windows[1].IsSelected);
    }
}
