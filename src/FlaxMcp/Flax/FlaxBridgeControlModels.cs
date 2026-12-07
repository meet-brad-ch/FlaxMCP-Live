namespace FlaxMcp.Flax;

/// <summary>The editor's undo history after an undo or a redo.</summary>
/// <param name="Action">The name of the action that the call undid or redid.</param>
/// <param name="UndoCount">The actions that the editor can still undo.</param>
/// <param name="RedoCount">The actions that the editor can redo.</param>
/// <param name="NextUndo">The name of the next action to undo, or null when there is none.</param>
/// <param name="NextRedo">The name of the next action to redo, or null when there is none.</param>
public sealed record FlaxUndoResult(string Action, int UndoCount, int RedoCount, string? NextUndo, string? NextRedo);

/// <summary>The view of the editor's Scene viewport.</summary>
/// <param name="Position">The camera position in world units (centimetres), double precision with large worlds.</param>
/// <param name="Yaw">The yaw, in degrees: 0 looks along +Z.</param>
/// <param name="Pitch">The pitch, in degrees: above 0 looks down, below 0 looks up; at most 88 in a perspective view.</param>
/// <param name="Direction">The unit view direction.</param>
/// <param name="FieldOfView">The vertical field of view, in degrees.</param>
public sealed record FlaxViewport(FlaxVector3 Position, double Yaw, double Pitch, FlaxVector3 Direction, double FieldOfView);

/// <summary>One window of the editor.</summary>
/// <param name="Title">The window's title, as its tab shows it.</param>
/// <param name="Type">The window's class name, for example "EditGameWindow" for the Scene viewport.</param>
/// <param name="IsSelected">Its tab is the selected tab of its dock panel.</param>
/// <param name="IsHidden">The window is closed or not shown.</param>
/// <param name="IsDocked">The window is in a dock panel, not floating.</param>
public sealed record FlaxEditorWindow(string Title, string Type, bool IsSelected, bool IsHidden, bool IsDocked);

/// <summary>The editor's windows.</summary>
/// <param name="Windows">The windows, in the editor's order.</param>
public sealed record FlaxEditorWindows(IReadOnlyList<FlaxEditorWindow> Windows);
