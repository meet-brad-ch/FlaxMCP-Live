namespace FlaxMcp.Flax;

/// <summary>A scene that the editor has open.</summary>
/// <param name="Name">The scene's name.</param>
/// <param name="SceneId">The scene's id.</param>
public sealed record FlaxOpenScene(string Name, string SceneId);

/// <summary>A new scene file.</summary>
/// <param name="Path">The scene file's absolute path.</param>
/// <param name="SceneId">The new scene's id.</param>
public sealed record FlaxCreatedScene(string Path, string SceneId);

/// <summary>The scenes that the editor has open after a change.</summary>
/// <param name="Scenes">The open scenes.</param>
public sealed record FlaxOpenScenes(IReadOnlyList<FlaxOpenScene> Scenes);

/// <summary>The copy of a scene that the editor opened in the original's place.</summary>
/// <param name="Path">The copy's absolute path.</param>
/// <param name="SceneId">The copy's id, new.</param>
/// <param name="Scenes">The open scenes after the change.</param>
public sealed record FlaxSavedSceneCopy(string Path, string SceneId, IReadOnlyList<FlaxOpenScene> Scenes);
