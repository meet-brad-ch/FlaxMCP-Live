using System.ComponentModel;
using FlaxMcp.Flax;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace FlaxMcp.Tools;

/// <summary>The control of the live editor itself: undo and redo, the Scene viewport's view, and the windows.</summary>
[McpServerToolType]
public sealed class EditorControlTools
{
    /// <summary>The largest pitch, in degrees.</summary>
    internal const double MaxPitch = 90;

    /// <summary>The bridge client that controls the editor.</summary>
    private readonly IFlaxEditorControlClient _client;

    /// <summary>Creates the tools.</summary>
    /// <param name="client">Controls the editor through the bridge.</param>
    public EditorControlTools(IFlaxEditorControlClient client)
    {
        _client = client;
    }

    /// <summary>Undoes the newest editor action.</summary>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The undone action and the history after it.</returns>
    [McpServerTool(Name = "editor_undo", UseStructuredContent = true)]
    [Description(
        "Undoes the newest action of the editor's undo history, as Ctrl+Z does: an action of a person or of a live " +
        "editor tool. Returns the undone action's name and the undo and redo counts after it. Fails when there is " +
        "nothing to undo, and while the editor plays."
    )]
    public Task<FlaxUndoResult> UndoAsync(CancellationToken cancellationToken = default)
    {
        return _client.UndoAsync(cancellationToken);
    }

    /// <summary>Redoes the newest undone action.</summary>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The redone action and the history after it.</returns>
    [McpServerTool(Name = "editor_redo", UseStructuredContent = true)]
    [Description(
        "Redoes the newest undone action of the editor, as Ctrl+Y does. Returns the action's name and the undo and " +
        "redo counts after it. Fails when there is nothing to redo, and while the editor plays."
    )]
    public Task<FlaxUndoResult> RedoAsync(CancellationToken cancellationToken = default)
    {
        return _client.RedoAsync(cancellationToken);
    }

    /// <summary>Reads the Scene viewport's view.</summary>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The view.</returns>
    [McpServerTool(Name = "editor_get_viewport", ReadOnly = true, UseStructuredContent = true)]
    [Description(
        "Returns the editor's Scene viewport view. The camera position is in world units (centimetres, double " +
        "precision with large worlds). The yaw and pitch are in degrees. Also returns the unit view direction " +
        "and the field of view."
    )]
    public Task<FlaxViewport> GetViewportAsync(CancellationToken cancellationToken = default)
    {
        return _client.GetViewportAsync(cancellationToken);
    }

    /// <summary>Moves the Scene viewport.</summary>
    /// <param name="position">The camera position, or null to keep it.</param>
    /// <param name="yaw">The yaw in degrees, or null to keep it.</param>
    /// <param name="pitch">The pitch in degrees, or null to keep it.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The view after the move.</returns>
    /// <exception cref="McpException">A value is not finite, or the pitch is outside -90..90.</exception>
    [McpServerTool(Name = "editor_set_viewport", UseStructuredContent = true)]
    [Description(
        "Moves the editor's Scene viewport camera. Each value is optional, and an omitted value stays. The " +
        "position is in world units (centimetres). The yaw and pitch are in degrees. Yaw 0 looks along +Z. A " +
        "pitch above 0 looks down, and a pitch below 0 looks up. A perspective view keeps the pitch within " +
        "-88..88. Returns the new view. Use it to frame a view before editor_screenshot or " +
        "editor_camera_screenshot."
    )]
    public Task<FlaxViewport> SetViewportAsync(
        [Description("Camera position {x, y, z} in centimetres, or omit to keep it.")] FlaxVector3? position = null,
        [Description("Yaw in degrees, or omit to keep it.")] double? yaw = null,
        [Description("Pitch in degrees, -90..90, or omit to keep it.")] double? pitch = null,
        CancellationToken cancellationToken = default)
    {
        if (position is not null)
        {
            ToolArgumentChecks.CheckVector(position, nameof(position));
        }

        if (yaw is not null)
        {
            ToolArgumentChecks.CheckFinite(yaw.Value, nameof(yaw));
        }

        if (pitch is not null)
        {
            CheckPitch(pitch.Value);
        }

        return _client.SetViewportAsync(position, yaw, pitch, cancellationToken);
    }

    /// <summary>Moves the Scene viewport until it shows an actor.</summary>
    /// <param name="actorId">The actor's id.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The view after the move.</returns>
    /// <exception cref="McpException">The actor id is empty.</exception>
    [McpServerTool(Name = "editor_focus_actor", UseStructuredContent = true)]
    [Description(
        "Moves the editor's Scene viewport camera so that it shows the actor, as the F key does for a selection. " +
        "It selects the Scene tab first, because the camera moves only in the selected tab. Returns the view after " +
        "the move."
    )]
    public Task<FlaxViewport> FocusActorAsync(
        [Description("The actor's id (from editor_scene_graph or editor_find_actors).")] string actorId,
        CancellationToken cancellationToken = default)
    {
        string trimmed = ToolArgumentChecks.RequireText(actorId, nameof(actorId));
        return _client.FocusActorAsync(trimmed, cancellationToken);
    }

    /// <summary>Lists the editor's windows.</summary>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The windows.</returns>
    [McpServerTool(Name = "editor_windows", ReadOnly = true, UseStructuredContent = true)]
    [Description(
        "Lists the editor's windows. For each window: the title, the class name, and whether its tab is " +
        "selected, whether it is hidden and whether it is docked. EditGameWindow is the Scene viewport, and " +
        "GameWindow is the Game view. editor_screenshot needs the Scene window's tab selected."
    )]
    public Task<FlaxEditorWindows> ListWindowsAsync(CancellationToken cancellationToken = default)
    {
        return _client.ListWindowsAsync(cancellationToken);
    }

    /// <summary>Shows and selects the tab of a window.</summary>
    /// <param name="title">The window's title.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The window after the selection.</returns>
    /// <exception cref="McpException">The title is empty.</exception>
    [McpServerTool(Name = "editor_select_window", UseStructuredContent = true)]
    [Description(
        "Shows the editor window with the given title and selects its tab. For example, select 'Scene' before " +
        "editor_screenshot, or 'Game' to see the game view. The title must name exactly one window (see " +
        "editor_windows). Otherwise the call fails and lists the titles."
    )]
    public Task<FlaxEditorWindow> SelectWindowAsync(
        [Description("The window's title, as editor_windows lists it.")] string title,
        CancellationToken cancellationToken = default)
    {
        string given = ToolArgumentChecks.RequireText(title, nameof(title));
        return _client.SelectWindowAsync(given, cancellationToken);
    }

    /// <summary>Checks that a pitch lies in -90..90 degrees.</summary>
    /// <param name="pitch">The pitch, in degrees.</param>
    /// <exception cref="McpException">The pitch is not finite or out of range.</exception>
    private static void CheckPitch(double pitch)
    {
        ToolArgumentChecks.CheckFinite(pitch, nameof(pitch));
        if (pitch < -MaxPitch || pitch > MaxPitch)
        {
            throw new McpException($"pitch {pitch} is out of range: it must be -90..90 degrees.");
        }
    }
}
