using FlaxMcp.Flax;
using FlaxMcp.Tools;
using ModelContextProtocol;
using Xunit;

namespace FlaxMcp.Tests.Tools;

/// <summary>The editor control tools check their values and forward them to the bridge.</summary>
public sealed class EditorControlToolsTests
{
    /// <summary>A view that the stub returns.</summary>
    private static readonly FlaxViewport View = new(new FlaxVector3(1, 2, 3), 30, -10, new FlaxVector3(0, 0, 1), 60);

    /// <summary>An undo returns the bridge's result.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task UndoAsync_ReturnsTheBridgeResult()
    {
        var client = new StubControlClient();
        var tool = new EditorControlTools(client);

        FlaxUndoResult result = await tool.UndoAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Move", result.Action);
        Assert.Equal("undo", client.LastCall);
    }

    /// <summary>A redo returns the bridge's result.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task RedoAsync_ReturnsTheBridgeResult()
    {
        var client = new StubControlClient();
        var tool = new EditorControlTools(client);

        FlaxUndoResult result = await tool.RedoAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Move", result.Action);
        Assert.Equal("redo", client.LastCall);
    }

    /// <summary>A viewport read returns the bridge's view.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task GetViewportAsync_ReturnsTheBridgeResult()
    {
        var client = new StubControlClient();
        var tool = new EditorControlTools(client);

        FlaxViewport view = await tool.GetViewportAsync(TestContext.Current.CancellationToken);

        Assert.Equal(View, view);
    }

    /// <summary>The given values reach the bridge; an omitted value stays null.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task SetViewportAsync_ForwardsTheGivenValues()
    {
        var client = new StubControlClient();
        var tool = new EditorControlTools(client);
        var position = new FlaxVector3(5_000_000.123, 200, -300);

        await tool.SetViewportAsync(position, null, -45, TestContext.Current.CancellationToken);

        Assert.Equal(position, client.Position);
        Assert.Null(client.Yaw);
        Assert.Equal(-45, client.Pitch);
    }

    /// <summary>A value that is not finite, or a pitch outside -90..90, is refused before the bridge is called.</summary>
    /// <param name="x">The position's x.</param>
    /// <param name="yaw">The yaw.</param>
    /// <param name="pitch">The pitch.</param>
    /// <returns>The test.</returns>
    [Theory]
    [InlineData(double.NaN, 0, 0)]
    [InlineData(0, double.PositiveInfinity, 0)]
    [InlineData(0, 0, 90.5)]
    [InlineData(0, 0, -91)]
    public async Task SetViewportAsync_WithAWrongValue_Throws(double x, double yaw, double pitch)
    {
        var client = new StubControlClient();
        var tool = new EditorControlTools(client);

        await Assert.ThrowsAsync<McpException>(() => tool.SetViewportAsync(
            new FlaxVector3(x, 0, 0), yaw, pitch, TestContext.Current.CancellationToken));

        Assert.Null(client.LastCall);
    }

    /// <summary>A focus sends the trimmed actor id; an empty id is refused.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task FocusActorAsync_ForwardsTheActorId()
    {
        var client = new StubControlClient();
        var tool = new EditorControlTools(client);

        await tool.FocusActorAsync(" abc ", TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<McpException>(() => tool.FocusActorAsync(" ", TestContext.Current.CancellationToken));

        Assert.Equal("abc", client.ActorId);
    }

    /// <summary>A window list returns the bridge's windows.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task ListWindowsAsync_ReturnsTheBridgeResult()
    {
        var client = new StubControlClient();
        var tool = new EditorControlTools(client);

        FlaxEditorWindows windows = await tool.ListWindowsAsync(TestContext.Current.CancellationToken);

        Assert.Equal("EditGameWindow", windows.Windows[0].Type);
    }

    /// <summary>A selection sends the title; an empty title is refused.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public async Task SelectWindowAsync_ForwardsTheTitle()
    {
        var client = new StubControlClient();
        var tool = new EditorControlTools(client);

        await tool.SelectWindowAsync("Game", TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<McpException>(() => tool.SelectWindowAsync("", TestContext.Current.CancellationToken));

        Assert.Equal("Game", client.Title);
    }

    /// <summary>A control client that records its requests.</summary>
    private sealed class StubControlClient : IFlaxEditorControlClient
    {
        /// <summary>A result of an undo or a redo.</summary>
        private static readonly FlaxUndoResult Step = new("Move", 1, 1, "Create", "Move");

        /// <summary>The last request's method, or null before one.</summary>
        public string? LastCall { get; private set; }

        /// <summary>The position of the last viewport move.</summary>
        public FlaxVector3? Position { get; private set; }

        /// <summary>The yaw of the last viewport move.</summary>
        public double? Yaw { get; private set; }

        /// <summary>The pitch of the last viewport move.</summary>
        public double? Pitch { get; private set; }

        /// <summary>The actor id of the last focus.</summary>
        public string? ActorId { get; private set; }

        /// <summary>The title of the last window selection.</summary>
        public string? Title { get; private set; }

        /// <inheritdoc />
        public Task<FlaxUndoResult> UndoAsync(CancellationToken cancellationToken = default)
        {
            LastCall = "undo";
            return Task.FromResult(Step);
        }

        /// <inheritdoc />
        public Task<FlaxUndoResult> RedoAsync(CancellationToken cancellationToken = default)
        {
            LastCall = "redo";
            return Task.FromResult(Step);
        }

        /// <inheritdoc />
        public Task<FlaxViewport> GetViewportAsync(CancellationToken cancellationToken = default)
        {
            LastCall = "get_viewport";
            return Task.FromResult(View);
        }

        /// <inheritdoc />
        public Task<FlaxViewport> SetViewportAsync(
            FlaxVector3? position, double? yaw, double? pitch, CancellationToken cancellationToken = default)
        {
            LastCall = "set_viewport";
            Position = position;
            Yaw = yaw;
            Pitch = pitch;
            return Task.FromResult(View);
        }

        /// <inheritdoc />
        public Task<FlaxViewport> FocusActorAsync(string actorId, CancellationToken cancellationToken = default)
        {
            LastCall = "focus_actor";
            ActorId = actorId;
            return Task.FromResult(View);
        }

        /// <inheritdoc />
        public Task<FlaxEditorWindows> ListWindowsAsync(CancellationToken cancellationToken = default)
        {
            LastCall = "windows";
            FlaxEditorWindow scene = new("Scene", "EditGameWindow", true, false, true);
            return Task.FromResult(new FlaxEditorWindows([scene]));
        }

        /// <inheritdoc />
        public Task<FlaxEditorWindow> SelectWindowAsync(string title, CancellationToken cancellationToken = default)
        {
            LastCall = "select_window";
            Title = title;
            return Task.FromResult(new FlaxEditorWindow(title, "GameWindow", true, false, true));
        }
    }
}
