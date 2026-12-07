using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using FlaxEditor.Viewport;
using FlaxEditor.Viewport.Cameras;
using FlaxEditor.Windows;
using FlaxEngine;

namespace FlaxMcpBridge.Editor;

/// <summary>The control of the editor itself: undo and redo, the Scene viewport's view, and the windows.</summary>
internal sealed partial class PipeBridgeServer
{
    /// <summary>The largest pitch that a request may give, in degrees.</summary>
    private const double MaxViewportPitch = 90;

    /// <summary>The longest wait for the camera's move of a focus, in milliseconds. The move itself takes 0.5 s.</summary>
    private const int FocusMoveTimeoutMilliseconds = 2000;

    /// <summary>Undoes the newest editor action.</summary>
    /// <returns>The undone action and the history after it.</returns>
    /// <exception cref="InvalidOperationException">The editor plays, or there is nothing to undo.</exception>
    private static Task<object> UndoAsync()
    {
        return InvokeOnUpdateAsync(() => PerformUndoStep(true));
    }

    /// <summary>Redoes the newest undone action.</summary>
    /// <returns>The redone action and the history after it.</returns>
    /// <exception cref="InvalidOperationException">The editor plays, or there is nothing to redo.</exception>
    private static Task<object> RedoAsync()
    {
        return InvokeOnUpdateAsync(() => PerformUndoStep(false));
    }

    /// <summary>Undoes or redoes one action. Main thread only.</summary>
    /// <param name="undo">True to undo, false to redo.</param>
    /// <returns>The action and the history after it.</returns>
    /// <exception cref="InvalidOperationException">The editor plays, or there is no action to undo or redo.</exception>
    private static object PerformUndoStep(bool undo)
    {
        string verb = undo ? "undo" : "redo";
        if (FlaxEditor.Editor.IsPlayMode)
        {
            throw new InvalidOperationException($"The editor is in play mode: stop it before an {verb}.");
        }

        FlaxEditor.Undo history = FlaxEditor.Editor.Instance.Undo;
        bool canStep = undo ? history.CanUndo : history.CanRedo;
        if (!canStep)
        {
            throw new InvalidOperationException($"The editor has no action to {verb}.");
        }

        string action = undo ? history.FirstUndoName : history.FirstRedoName;
        if (undo)
        {
            history.PerformUndo();
        }
        else
        {
            history.PerformRedo();
        }

        return BuildUndoResult(history, action);
    }

    /// <summary>The answer of an undo or a redo.</summary>
    /// <param name="history">The editor's undo history.</param>
    /// <param name="action">The name of the action that the call undid or redid.</param>
    /// <returns>The action and the counts and names of the history.</returns>
    private static object BuildUndoResult(FlaxEditor.Undo history, string action)
    {
        string? nextUndo = null;
        if (history.CanUndo)
        {
            nextUndo = history.FirstUndoName;
        }

        string? nextRedo = null;
        if (history.CanRedo)
        {
            nextRedo = history.FirstRedoName;
        }

        return new
        {
            action,
            undoCount = history.UndoOperationsStack.HistoryCount,
            redoCount = history.UndoOperationsStack.ReverseCount,
            nextUndo,
            nextRedo,
        };
    }

    /// <summary>Reads the Scene viewport's view.</summary>
    /// <returns>The view.</returns>
    /// <exception cref="InvalidOperationException">The editor has no Scene viewport.</exception>
    private static Task<object> GetViewportAsync()
    {
        return InvokeOnUpdateAsync(ReadSceneViewport);
    }

    /// <summary>Moves the Scene viewport. A missing value keeps the current one.</summary>
    /// <param name="root">The request, with the optional params position, yaw and pitch.</param>
    /// <returns>The view after the move.</returns>
    /// <exception cref="ArgumentException">A value is not finite, or the pitch is outside -90..90.</exception>
    /// <exception cref="InvalidOperationException">The editor has no Scene viewport.</exception>
    private static Task<object> SetViewportAsync(JsonElement root)
    {
        JsonElement? positionParam = OptionalObjectParam(root, "position");
        double? yaw = OptionalDoubleParam(root, "yaw");
        double? pitch = OptionalDoubleParam(root, "pitch");
        Vector3? position = null;
        if (positionParam is not null)
        {
            Vector3 parsed = ReadVector3(positionParam.Value);
            if (!IsFinite(parsed))
            {
                throw new ArgumentException($"position {parsed} is not finite.");
            }

            position = parsed;
        }

        CheckViewportAngles(yaw, pitch);
        return InvokeOnUpdateAsync(() => MoveViewport(position, yaw, pitch));
    }

    /// <summary>Checks the requested angles.</summary>
    /// <param name="yaw">The yaw in degrees, or null.</param>
    /// <param name="pitch">The pitch in degrees, or null.</param>
    /// <exception cref="ArgumentException">An angle is not finite, or the pitch is outside -90..90.</exception>
    private static void CheckViewportAngles(double? yaw, double? pitch)
    {
        if (yaw is not null && !double.IsFinite(yaw.Value))
        {
            throw new ArgumentException($"yaw {yaw} is not finite.");
        }

        if (pitch is not null && (!double.IsFinite(pitch.Value) || Math.Abs(pitch.Value) > MaxViewportPitch))
        {
            throw new ArgumentException($"pitch {pitch} is out of range: it must be -90..90 degrees.");
        }
    }

    /// <summary>Sets the Scene viewport's view. Main thread only.</summary>
    /// <param name="position">The camera position, or null to keep it.</param>
    /// <param name="yaw">The yaw in degrees, or null to keep it.</param>
    /// <param name="pitch">The pitch in degrees, or null to keep it. The viewport clamps it to its own limit.</param>
    /// <returns>The view after the move.</returns>
    /// <exception cref="InvalidOperationException">The editor has no Scene viewport.</exception>
    private static object MoveViewport(Vector3? position, double? yaw, double? pitch)
    {
        EditorViewport viewport = RequireSceneViewport();
        if (position is not null)
        {
            viewport.ViewPosition = position.Value;
        }

        if (yaw is not null)
        {
            viewport.Yaw = (float)yaw.Value;
        }

        if (pitch is not null)
        {
            viewport.Pitch = (float)pitch.Value;
        }

        return BuildViewport(viewport);
    }

    /// <summary>Moves the Scene viewport until it shows an actor, and waits for the camera's move to end.</summary>
    /// <param name="actorId">The actor's id.</param>
    /// <returns>The view after the move.</returns>
    /// <exception cref="InvalidOperationException">The editor has no Scene viewport, or the camera kept moving.</exception>
    private static async Task<object> FocusActorAsync(string actorId)
    {
        await InvokeOnUpdateAsync(() => StartFocus(actorId));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < FocusMoveTimeoutMilliseconds)
        {
            bool moving = (bool)await InvokeOnUpdateAsync(() => IsSceneCameraMoving());
            if (!moving)
            {
                return await InvokeOnUpdateAsync(ReadSceneViewport);
            }
        }

        throw new InvalidOperationException(
            $"The viewport camera still moved {FocusMoveTimeoutMilliseconds} ms after the focus started.");
    }

    /// <summary>Selects the Scene tab and starts the camera's move to an actor. Main thread only.</summary>
    /// <param name="actorId">The actor's id.</param>
    /// <returns>An empty object, for <see cref="InvokeOnUpdateAsync"/>.</returns>
    private static object StartFocus(string actorId)
    {
        Actor actor = FindActor(actorId);
        EditorViewport viewport = RequireSceneViewport();
        // The camera moves only while the Scene tab is selected: a tab that is not selected does not update.
        FlaxEditor.Editor.Instance.Windows.EditWin.SelectTab(false);
        viewport.ViewportCamera.ShowActor(actor);
        return new object();
    }

    /// <summary>The Scene viewport's view. Main thread only.</summary>
    /// <returns>The view.</returns>
    /// <exception cref="InvalidOperationException">The editor has no Scene viewport.</exception>
    private static object ReadSceneViewport()
    {
        EditorViewport viewport = RequireSceneViewport();
        return BuildViewport(viewport);
    }

    /// <summary>Tells whether the Scene viewport's camera still runs an eased move. Main thread only.</summary>
    /// <returns>True while the camera moves.</returns>
    /// <exception cref="InvalidOperationException">The editor has no Scene viewport.</exception>
    private static bool IsSceneCameraMoving()
    {
        EditorViewport viewport = RequireSceneViewport();
        return IsCameraMoving(viewport);
    }

    /// <summary>Tells whether the viewport's camera still runs an eased move. Main thread only.</summary>
    /// <param name="viewport">The viewport.</param>
    /// <returns>True while an FPS camera moves; false for a camera without eased moves.</returns>
    private static bool IsCameraMoving(EditorViewport viewport)
    {
        if (viewport.ViewportCamera is FPSCamera camera)
        {
            return camera.IsAnimatingMove;
        }

        return false;
    }

    /// <summary>The Scene viewport. Main thread only.</summary>
    /// <returns>The viewport.</returns>
    /// <exception cref="InvalidOperationException">The editor has no Scene window.</exception>
    private static EditorViewport RequireSceneViewport()
    {
        EditGameWindow? window = FlaxEditor.Editor.Instance.Windows.EditWin;
        if (window?.Viewport is null)
        {
            throw new InvalidOperationException("The editor has no Scene viewport (a headless editor has none).");
        }

        return window.Viewport;
    }

    /// <summary>The answer of a viewport request.</summary>
    /// <param name="viewport">The viewport.</param>
    /// <returns>The position, yaw, pitch, direction and field of view.</returns>
    private static object BuildViewport(EditorViewport viewport)
    {
        Vector3 position = viewport.ViewPosition;
        Float3 direction = viewport.ViewDirection;
        object positionValue = BuildVector3(position.X, position.Y, position.Z);
        object directionValue = BuildVector3(direction.X, direction.Y, direction.Z);
        double yaw = viewport.Yaw;
        double pitch = viewport.Pitch;
        double fieldOfView = viewport.FieldOfView;
        return new { position = positionValue, yaw, pitch, direction = directionValue, fieldOfView };
    }

    /// <summary>Lists the editor's windows.</summary>
    /// <returns>The windows.</returns>
    private static Task<object> ListWindowsAsync()
    {
        return InvokeOnUpdateAsync(() =>
        {
            List<object> windows = FlaxEditor.Editor.Instance.Windows.Windows.Select(BuildWindow).ToList();
            return new { windows };
        });
    }

    /// <summary>Shows and selects the tab of the window with a title, and reads it again on the next update.</summary>
    /// <param name="title">The window's title.</param>
    /// <returns>The window after the selection.</returns>
    /// <exception cref="InvalidOperationException">No window or more than one window has the title.</exception>
    private static async Task<object> SelectWindowAsync(string title)
    {
        var window = (EditorWindow)await InvokeOnUpdateAsync(() => FocusWindow(title));
        return await InvokeOnUpdateAsync(() => BuildWindow(window));
    }

    /// <summary>Finds the one window with a title and shows and selects it. Main thread only.</summary>
    /// <param name="title">The window's title.</param>
    /// <returns>The window.</returns>
    /// <exception cref="InvalidOperationException">No window or more than one window has the title.</exception>
    private static object FocusWindow(string title)
    {
        List<EditorWindow> windows = FlaxEditor.Editor.Instance.Windows.Windows;
        List<EditorWindow> matches = windows.Where(window => window.Title == title).ToList();
        if (matches.Count != 1)
        {
            string titles = string.Join(", ", windows.Select(window => $"'{window.Title}'"));
            throw new InvalidOperationException($"{matches.Count} windows have the title '{title}'. The titles: {titles}.");
        }

        EditorWindow found = matches[0];
        found.FocusOrShow();
        return found;
    }

    /// <summary>The answer of one window.</summary>
    /// <param name="window">The window.</param>
    /// <returns>The title, type, and the selected, hidden and docked states.</returns>
    private static object BuildWindow(EditorWindow window)
    {
        string type = window.GetType().Name;
        return new
        {
            title = window.Title,
            type,
            isSelected = window.IsSelected,
            isHidden = window.IsHidden,
            isDocked = window.IsDocked,
        };
    }

    /// <summary>Reads an optional number parameter.</summary>
    /// <param name="root">The request.</param>
    /// <param name="name">The parameter's name.</param>
    /// <returns>The number, or null when the parameter is missing or null.</returns>
    /// <exception cref="ArgumentException">The parameter is not a number.</exception>
    private static double? OptionalDoubleParam(JsonElement root, string name)
    {
        if (!TryGetOptionalParam(root, name, out JsonElement value))
        {
            return null;
        }

        if (!value.TryGetDouble(out double number))
        {
            throw new ArgumentException($"params.{name} must be a number.");
        }

        return number;
    }
}
