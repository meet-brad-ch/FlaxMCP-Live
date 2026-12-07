namespace FlaxMcp.Flax;

/// <summary>The control of the editor itself: undo and redo, the Scene viewport's view, and the windows.</summary>
public interface IFlaxEditorControlClient
{
    /// <summary>Undoes the newest editor action.</summary>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The undone action and the history after it.</returns>
    Task<FlaxUndoResult> UndoAsync(CancellationToken cancellationToken = default);

    /// <summary>Redoes the newest undone action.</summary>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The redone action and the history after it.</returns>
    Task<FlaxUndoResult> RedoAsync(CancellationToken cancellationToken = default);

    /// <summary>Reads the Scene viewport's view.</summary>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The view.</returns>
    Task<FlaxViewport> GetViewportAsync(CancellationToken cancellationToken = default);

    /// <summary>Moves the Scene viewport. A null value keeps the current one.</summary>
    /// <param name="position">The camera position, or null.</param>
    /// <param name="yaw">The yaw in degrees, or null.</param>
    /// <param name="pitch">The pitch in degrees, -90 to 90 (above 0 looks down), or null.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The view after the move.</returns>
    Task<FlaxViewport> SetViewportAsync(FlaxVector3? position, double? yaw, double? pitch, CancellationToken cancellationToken = default);

    /// <summary>Moves the Scene viewport until it shows an actor.</summary>
    /// <param name="actorId">The actor's id.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The view after the move.</returns>
    Task<FlaxViewport> FocusActorAsync(string actorId, CancellationToken cancellationToken = default);

    /// <summary>Lists the editor's windows.</summary>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The windows.</returns>
    Task<FlaxEditorWindows> ListWindowsAsync(CancellationToken cancellationToken = default);

    /// <summary>Shows and selects the tab of the window with a title.</summary>
    /// <param name="title">The window's title.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The window after the selection.</returns>
    Task<FlaxEditorWindow> SelectWindowAsync(string title, CancellationToken cancellationToken = default);
}

/// <summary>The editor control requests of the bridge client.</summary>
public sealed partial class FlaxBridgeClient : IFlaxEditorControlClient
{
    /// <inheritdoc />
    public Task<FlaxUndoResult> UndoAsync(CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxUndoResult>(RequireHandshake(), "undo", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxUndoResult> RedoAsync(CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxUndoResult>(RequireHandshake(), "redo", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxViewport> GetViewportAsync(CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxViewport>(RequireHandshake(), "get_viewport", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxViewport> SetViewportAsync(
        FlaxVector3? position, double? yaw, double? pitch, CancellationToken cancellationToken = default)
    {
        var parameters = new { position, yaw, pitch };
        return CallAsync<FlaxViewport>(RequireHandshake(), "set_viewport", parameters, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxViewport> FocusActorAsync(string actorId, CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxViewport>(RequireHandshake(), "focus_actor", new { actorId }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxEditorWindows> ListWindowsAsync(CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxEditorWindows>(RequireHandshake(), "windows", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlaxEditorWindow> SelectWindowAsync(string title, CancellationToken cancellationToken = default)
    {
        return CallAsync<FlaxEditorWindow>(RequireHandshake(), "select_window", new { title }, cancellationToken);
    }
}
