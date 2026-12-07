# Software requirements

These are the requirements of FlaxMCP-Live. They state what the server and its editor bridge do. Each tool has at
least one requirement. Appendix A lists every tool. `tools/requirements_check.py` checks the form of each requirement,
Appendix A against the code, and the trace from each requirement to its tests.

## Rules

- **One sentence, one intent.** Each statement is one EARS sentence with "shall":

  | Form | Template |
  | --- | --- |
  | Ubiquitous | FlaxMCP-Live shall *response*. |
  | Event | When *trigger*, FlaxMCP-Live shall *response*. |
  | Unwanted behaviour | If *condition*, then FlaxMCP-Live shall *response*. |
  | State | While *state*, FlaxMCP-Live shall *response*. |
  | Option | Where *feature*, FlaxMCP-Live shall *response*. |
  | Complex | The clauses in this order: Where, While, When or If, then the main clause. |

- **Words.** At most 25 words, active voice, no semicolons, Simplified Technical English. Values have units. These
  words are not used: fast, quickly, slow, appropriate, adequate, sufficient, user-friendly, easy, etc, and/or, as
  needed, as appropriate, if possible, usually, normally, minimal, maximum possible, state of the art, robust,
  flexible, efficient, may, should, could, some, several, many. Tool, parameter and code names are in `code` and do
  not count as these words.
- **Fields.** Each requirement has an ID (`SWR-nnnn`), a title, the statement, the rationale, the verification method
  and the verification criteria. An ID is never used again after its requirement is removed. The method is test,
  analysis, inspection or demonstration.
- **Trace.** The criteria of a requirement verified by test name its tests as `` `TestClass.TestMethod` ``. Each named
  test must exist in `tests/FlaxMcp.Tests`. The trace is in this document, not in the tests, so that the upstream test
  files do not change (MAINTAINING.md, "Keep the seams small"). A requirement verified by demonstration names its
  step of `tools/live_acceptance.py` as `` `live:step_name` ``. A requirement verified by inspection or analysis names
  its evidence.

## Server and configuration

### SWR-0001 Project binding
- **Statement:** FlaxMCP-Live shall bind the one Flax project that `FLAX_PROJECT_PATH` names, as a `.flaxproj` file or a folder with exactly one.
- **Rationale:** Every tool works on one project. A folder with two projects is ambiguous.
- **Method:** test
- **Criteria:** `FlaxMcpOptionsTests.ResolveProjectFile_PointingDirectlyAtFile_ReturnsIt`,
  `FlaxMcpOptionsTests.ResolveProjectFile_PointingAtDirectoryWithOneProject_ReturnsIt`,
  `FlaxMcpOptionsTests.ResolveContentDirectory_ReturnsContentSubfolderOfProject`.

### SWR-0002 Invalid project path
- **Statement:** If `FLAX_PROJECT_PATH` is missing, names no project or names a folder with two or more projects, then FlaxMCP-Live shall stop at startup with the reason.
- **Rationale:** A server bound to the wrong project or to none gives wrong answers.
- **Method:** test
- **Criteria:** `FlaxMcpOptionsTests.ResolveProjectFile_WithMissingProjectPath_Throws`,
  `FlaxMcpOptionsTests.ResolveProjectFile_PointingAtMissingFile_Throws`,
  `FlaxMcpOptionsTests.ResolveProjectFile_PointingAtDirectoryWithNoProject_Throws`,
  `FlaxMcpOptionsTests.ResolveProjectFile_PointingAtDirectoryWithMultipleProjects_ThrowsListingThem`,
  `FlaxMcpOptionsTests.ResolveProjectFile_PointingAtMissingDirectory_Throws`,
  `FlaxMcpOptionsValidatorTests.Validate_WithMissingProjectPath_Fails`,
  `FlaxMcpOptionsValidatorTests.Validate_WithValidOptions_Succeeds`.

### SWR-0003 Engine location
- **Statement:** FlaxMCP-Live shall use the engine that `FLAX_ENGINE_PATH` names, or else an engine that the Flax Launcher registered.
- **Rationale:** The headless tools start the editor of the engine.
- **Method:** test
- **Criteria:** `EngineLocatorTests.ParseVersionsFile_WithSinglePair_ReturnsThatPath`,
  `EngineLocatorTests.ParseVersionsFile_WithMultiplePairs_ReturnsEachPath`,
  `EngineLocatorTests.ParseVersionsFile_WithNoLines_ReturnsEmpty`,
  `EngineLocatorTests.Resolve_WithValidExplicitPath_ReturnsIt`,
  `EngineLocatorTests.ResolveEditorExecutable_BuildsWin64PathForTheGivenConfig`.

### SWR-0004 Invalid engine
- **Statement:** If the engine folder has no `Flax.flaxproj` or no editor executable, then FlaxMCP-Live shall stop at startup with the reason.
- **Rationale:** Without the editor executable, the headless tools cannot run.
- **Method:** test
- **Criteria:** `EngineLocatorTests.Resolve_WithExplicitPathMissingFlaxproj_Throws`,
  `FlaxMcpOptionsValidatorTests.Validate_WithInvalidEnginePath_Fails`,
  `FlaxMcpOptionsValidatorTests.Validate_WithMissingEditorExecutable_Fails`.

### SWR-0005 Toolset selection
- **Statement:** Where `FLAX_TOOLSETS` names toolsets, FlaxMCP-Live shall register only the tools of those toolsets and of the `server` toolset.
- **Rationale:** A client can limit the tools that it sees.
- **Method:** test
- **Criteria:** `ToolsetsTests.Resolve_WithoutSelection_ReturnsEveryToolset`,
  `ToolsetsTests.Resolve_WithSelection_KeepsServerToolsetAndSelectedOnes`,
  `ToolsetsTests.Resolve_IsCaseInsensitiveAndIgnoresDuplicates`,
  `ToolsetsLiveTests.Resolve_Editor_ReturnsAllEditorToolClasses`,
  `ToolRegistrationTests.AddTools_WithToolsetSelection_AlwaysKeepsServerToolset`,
  `ToolRegistrationTests.AddTools_WithDefaults_RegistersEveryTool`.

### SWR-0006 Unknown toolset
- **Statement:** If `FLAX_TOOLSETS` names an unknown toolset, then FlaxMCP-Live shall stop at startup and list the valid toolset names.
- **Rationale:** A misspelt toolset must not silently remove tools.
- **Method:** test
- **Criteria:** `ToolsetsTests.Resolve_WithUnknownToolset_ThrowsListingValidNames`.

### SWR-0007 Read-only mode
- **Statement:** Where `FLAX_READ_ONLY` is on, FlaxMCP-Live shall register no tool that can change a file, an asset or the editor state.
- **Rationale:** An inspection client must not be able to change the project.
- **Method:** test
- **Criteria:** `ToolRegistrationTests.AddTools_WithReadOnly_OnlyRegistersReadOnlyTools`,
  `ToolRegistrationTests.AddTools_WithReadOnly_ExcludesWriteToolsButKeepsTheirReadOnlySiblings`,
  `ServerInstructionsTests.Build_WithReadOnly_StatesTheRestriction`,
  `ServerInstructionsTests.Build_WithoutReadOnly_OmitsTheRestriction`,
  `WorkflowPromptsTests.AddPrompts_WithReadOnly_DoesNotRegister`.

### SWR-0008 Code execution gate
- **Statement:** FlaxMCP-Live shall register `editor_execute_csharp` and `editor_invoke_method` only while `FLAX_ALLOW_CODE_EXECUTION` is on and `FLAX_READ_ONLY` is off.
- **Rationale:** These tools run any code with the editor's permissions.
- **Method:** test
- **Criteria:** `ToolRegistrationTests.AddTools_WithCodeExecutionEnabled_RegistersExecuteCSharp`,
  `ToolRegistrationTests.AddTools_WithCodeExecutionAndReadOnly_ExcludesExecuteCSharp`.

### SWR-0009 Failure reasons
- **Statement:** If a tool call fails, then FlaxMCP-Live shall return the exception type and message to the client.
- **Rationale:** The MCP SDK hides the message of every exception that is not an `McpException`.
- **Method:** test
- **Criteria:** `ToolErrorsTests.CallTool_ArgumentException_TheClientReadsTheReason`,
  `ToolErrorsTests.CallTool_McpException_TheMessageIsNotWrappedAgain`,
  `ToolErrorsTests.CallTool_WithoutTheFilter_TheReasonIsLost`.

### SWR-0010 Output schemas
- **Statement:** FlaxMCP-Live shall publish an output schema for each tool with a structured result and write every property that the schema requires.
- **Rationale:** A client checks each result against its schema.
- **Method:** test
- **Criteria:** `ToolRegistrationTests.AddTools_PublishesOutputSchemasForStructuredResults`,
  `ToolSerializationTests.Options_WriteNullProperties_TheOutputSchemaRequires`.

### SWR-0011 No boolean schemas
- **Statement:** FlaxMCP-Live shall write the empty schema `{}` in place of the boolean schema `true` in each tool schema.
- **Rationale:** A client that uses the MCP TypeScript SDK refuses the whole tool list for one boolean schema.
- **Method:** test
- **Criteria:** `ToolSerializationTests.ToolSchemas_HaveNoBooleanSchemas_TypeScriptClientsRejectThem`.

### SWR-0012 Server identity
- **Statement:** FlaxMCP-Live shall give the name FlaxMCP-Live and its release version with its label in the MCP handshake and in `server_info`.
- **Rationale:** A client must know which server and which release it talks to.
- **Method:** test
- **Criteria:** `ServerIdentityTests.Create_GivesTheForkNameAndTheReleaseVersion`,
  `ServerInfoToolLiveTests.GetServerInfo_ReportsTheReleaseVersionWithItsLabel`,
  `ServerInfoToolTests.GetServerInfo_ReturnsFlaxMcpName`,
  `ServerInfoToolTests.GetServerInfo_ReportsTheHandshakeIdentity`.

### SWR-0013 Tool descriptions
- **Statement:** FlaxMCP-Live shall replace the descriptions of named upstream tools from one table, and each table entry shall name a registered tool.
- **Rationale:** The fork improves upstream descriptions without a change to the upstream files.
- **Method:** test
- **Criteria:** `ToolDescriptionsTests.Overrides_NameRegisteredTools_ARenamedToolFails`,
  `ToolDescriptionsTests.RegisteredTool_WithOverride_ReportsTheOverride`,
  `ToolDescriptionsTests.RegisteredTool_WithoutOverride_KeepsItsAttributeText`.

### SWR-0014 Server instructions
- **Statement:** FlaxMCP-Live shall give the client instructions that name the bound project and the number of registered tools.
- **Rationale:** The client must know the project and the size of the tool list at the start.
- **Method:** test
- **Criteria:** `ServerInstructionsTests.Build_MentionsProjectPathAndToolCount`.

### SWR-0015 Diagnosis prompt
- **Statement:** FlaxMCP-Live shall offer the prompt `diagnose_build_failure`, which combines `build_compile_scripts` and `logs_errors`.
- **Rationale:** The prompt tells compiler failures apart from engine and configuration errors.
- **Method:** test
- **Criteria:** `WorkflowPromptsTests.AddPrompts_WithDefaults_RegistersDiagnoseBuildFailure`.

### SWR-0016 Bridge status
- **Statement:** When the client calls `flax_status`, FlaxMCP-Live shall report whether the bound project has a reachable editor bridge with a matching protocol, and its session data.
- **Rationale:** Each live tool needs the bridge. The client checks it first.
- **Method:** test
- **Criteria:** `ServerInfoToolTests.GetFlaxStatusAsync_ReturnsBridgeClientStatus`,
  `FlaxBridgeClientTests.GetStatusAsync_WithoutHandshake_ReturnsDisconnected`,
  `FlaxBridgeClientTests.GetStatusAsync_WithReachableBridge_ReturnsHandshakeMetadata`,
  `FlaxBridgeClientTests.GetStatusAsync_WithStaleHandshake_ReturnsDisconnected`,
  `FlaxBridgeClientTests.GetStatusAsync_WithInvalidBridgeResponse_ReturnsDisconnected`,
  `FlaxBridgeClientLiveTests.GetStatusAsync_WhenTheEditorProcessIsGone_ReportsDisconnectedWithTheReason`.

### SWR-0017 Latest Flax release
- **Statement:** FlaxMCP-Live shall work with the latest official Flax release, 1.13.7014.1.
- **Rationale:** Users install the official release with the Flax Launcher.
- **Method:** demonstration
- **Criteria:** On the launcher's 1.13.7014.1 editor, `live:engine_build` reads build 7014 and every other step of
  `tools/live_acceptance.py` passes.

### SWR-0018 Minimum Flax version
- **Statement:** The bridge shall declare Flax 1.13.7012 as its minimum engine, so that an older editor does not load it.
- **Rationale:** The bridge uses Flax 1.13 interfaces, and the asset header reader knows the 1.12 and 1.13 formats only.
- **Method:** inspection
- **Criteria:** `MinEngineVersion` is 1.13.7012 in `src/FlaxMcpBridge/FlaxMcpBridge.flaxproj`.

## The editor bridge

### SWR-0100 Protocol check
- **Statement:** If the server and the bridge plugin have different protocol versions, then FlaxMCP-Live shall refuse each live request and name both versions.
- **Rationale:** A message in another protocol gives wrong results.
- **Method:** test
- **Criteria:** `FlaxBridgeClientTests.PingAsync_WithMismatchedProtocol_ReportsVersions`.

### SWR-0101 No editor
- **Statement:** If no editor session of the bound project runs, then FlaxMCP-Live shall fail each live tool with a reason that names the cause.
- **Rationale:** A live tool without an editor cannot know the live state.
- **Method:** test
- **Criteria:** `FlaxBridgeClientTests.PingAsync_WithoutHandshake_ThrowsClientVisibleErrorWithoutProjectPath`,
  `FlaxBridgeClientTests.PingAsync_WithStaleHandshake_ThrowsClientVisibleError`,
  `FlaxBridgeClientTests.PingAsync_WhenBridgeDisconnects_ReportsClearError`,
  `FlaxBridgeClientLiveTests.PingAsync_WhenTheEditorProcessIsGone_SaysSo`,
  `ContentToolsTests.GetMaterialDetailsAsync_WithoutBridge_ThrowsClientVisibleError`.

### SWR-0102 Bridge errors
- **Statement:** If the bridge refuses a request, then FlaxMCP-Live shall return the bridge's error code and message to the client.
- **Rationale:** The code tells the client what to do next.
- **Method:** test
- **Criteria:** `FlaxBridgeClientTests.PingAsync_WithStructuredError_ReportsCodeAndMessage`,
  `EditorToolsTests.CreateBoxColliderAsync_WithMissingParent_PropagatesBridgeErrorWithoutResult`,
  `BridgeHostServerTests.Request_WhenThePluginThrows_FailsWithRequestFailed`,
  `BridgeHostServerTests.Request_ThatIsNotJson_FailsWithInvalidRequest`.

### SWR-0103 New editor session
- **Statement:** When the editor writes a new session handshake, FlaxMCP-Live shall connect the next request to the new session.
- **Rationale:** An editor restart must not need a server restart.
- **Method:** test
- **Criteria:** `FlaxBridgeClientTests.PingAsync_AfterHandshakeChanges_ConnectsToNewSession`,
  `BridgeHostServerTests.Attach_WritesTheHandshakeAndDisposeRemovesIt`,
  `BridgeHostServerTests.PipeNameFor_MatchesTheServersDerivation`.

### SWR-0104 Request limits
- **Statement:** FlaxMCP-Live shall wait at most 1 s to connect to the bridge and at most 5 s for the answer to one bridge request.
- **Rationale:** A blocked editor must not block the client without an end.
- **Method:** inspection
- **Criteria:** `ConnectionTimeout` and `RequestTimeout` in `src/FlaxMcp/Flax/FlaxBridgeClient.cs`.

### SWR-0105 Bridge host
- **Statement:** The bridge host shall keep the named pipe open while the editor reloads the scripts.
- **Rationale:** A reload must not disconnect the client.
- **Method:** test
- **Criteria:** `BridgeHostServerTests.Request_WithAttachedPlugin_IsAnsweredByThePlugin`,
  `BridgeHostServerTests.HostStatus_WithoutPlugin_IsAnsweredByTheHost`,
  `BridgeHostServerTests.Detach_OfAnOlderGeneration_KeepsTheCurrentPlugin`,
  `BridgeHostServerTests.Requests_FromTwoClientsAtOnce_AreBothAnswered`.

### SWR-0106 Request during a reload
- **Statement:** While no plugin is attached, the bridge host shall hold a request up to 10 s for the reloaded plugin, then answer `plugin_not_attached`.
- **Rationale:** A request sent during a reload gets an answer when the reload ends.
- **Method:** test
- **Criteria:** `BridgeHostServerTests.Request_WhileDetached_WaitsForThePluginToAttach`,
  `BridgeHostServerTests.Request_WithNoPluginWithinTheWait_FailsWithPluginNotAttached`.

### SWR-0107 Request interrupted by a reload
- **Statement:** If a reload interrupts a request, then the bridge host shall answer `interrupted_by_reload`, and FlaxMCP-Live shall send a read-only request one more time.
- **Rationale:** A query is safe to repeat. A command with unknown effects is not.
- **Method:** test
- **Criteria:** `BridgeHostServerTests.Request_InFlightWhenThePluginDetaches_FailsWithInterruptedByReload`,
  `FlaxBridgeClientLiveTests.Query_InterruptedByAReload_IsSentAgain`,
  `FlaxBridgeClientLiveTests.Command_InterruptedByAReload_IsNotSentAgain`.

### SWR-0108 Snippet compiler cache
- **Statement:** The bridge host shall keep compiled snippets in a cache of fixed size and drop the least recently used snippet first.
- **Rationale:** A repeated snippet must not compile again, and the cache must not grow without a limit.
- **Method:** test
- **Criteria:** `SnippetCacheTests.Find_ReturnsWhatWasStored`, `SnippetCacheTests.Store_WhenFull_DropsTheLeastRecentlyUsed`,
  `SnippetCacheTests.Store_UnderAnExistingKey_ReplacesTheImage`, `SnippetCacheTests.Constructor_WithoutCapacity_Throws`.

### SWR-0109 Large worlds
- **Statement:** FlaxMCP-Live shall read and write actor positions and vectors of an engine with large worlds as double-precision values.
- **Rationale:** Single precision loses centimetres a few kilometres from the origin.
- **Method:** demonstration
- **Criteria:** `live:large_world_position` reads back a position 50 km from the origin to within 1 mm.

### SWR-0110 Minimum engine
- **Statement:** If the engine is older than the project's `MinEngineVersion`, then FlaxMCP-Live shall refuse each headless editor run and name both versions.
- **Rationale:** An older editor exits with -1 and writes no log.
- **Method:** test
- **Criteria:** `EngineVersionCheckTests.Require_WithAnOlderEngine_ThrowsWithBothVersions`,
  `EngineVersionCheckTests.Require_WithoutMinEngineVersion_Passes`,
  `EngineVersionCheckTests.ReadMinimum_WithABadVersion_Throws`,
  `EngineVersionCheckTests.ReadEngineVersion_WithoutAVersion_Throws`,
  `EngineVersionCheckTests.Require_WithTrailingCommasAndComments_ReadsBothFiles`.

## Project tools

### SWR-0200 Project file
- **Statement:** When the client calls `project_info`, FlaxMCP-Live shall return the project's name, version, targets, references and default scene from the `.flaxproj` file.
- **Rationale:** The client orients itself without the editor.
- **Method:** test
- **Criteria:** `ProjectToolsTests.GetProjectInfo_ResolvesAndReadsTheProjectFile`,
  `FlaxProjectReaderTests.Read_ParsesRealisticFlaxprojDocument`,
  `FlaxProjectReaderTests.Read_WithMissingOptionalFields_FillsSensibleDefaults`.

### SWR-0201 Build targets
- **Statement:** When the client calls `project_targets`, FlaxMCP-Live shall return the game and editor target classes and their modules from the `*.Build.cs` files.
- **Rationale:** The client must know the modules that the build compiles.
- **Method:** test
- **Criteria:** `ProjectToolsTests.GetProjectTargets_ReadsBothTargetBuildFiles`,
  `FlaxBuildTargetReaderTests.Read_ParsesRealisticGameTargetFile`,
  `FlaxBuildTargetReaderTests.Read_HandlesUtf16EncodedFileWithBom`.

### SWR-0202 Missing build target
- **Statement:** If the project names no target or a target file is missing, then FlaxMCP-Live shall fail `project_targets` with the reason.
- **Rationale:** A partial target list hides modules.
- **Method:** test
- **Criteria:** `ProjectToolsTests.GetProjectTargets_WithMissingTargetNames_ThrowsClearError`,
  `FlaxBuildTargetReaderTests.Read_WithMissingFile_Throws`.

### SWR-0203 Project settings
- **Statement:** When the client calls `project_settings`, FlaxMCP-Live shall return the settings assets of `Content/` and `Content/Settings/` as structured JSON.
- **Rationale:** The settings change how the game builds and runs.
- **Method:** test
- **Criteria:** `ProjectToolsTests.GetProjectSettings_ReadsSettingsFromContentDirectory`,
  `FlaxProjectSettingsReaderTests.ReadAll_CollectsSettingsFromContentRootAndSettingsSubdirectory`,
  `FlaxProjectSettingsReaderTests.ReadAll_WithNoContentDirectory_ReturnsEmpty`,
  `FlaxProjectSettingsReaderTests.ReadAll_SkipsFilesWithoutADataProperty`,
  `FlaxProjectSettingsReaderTests.ReadAll_SkipsNonSettingsJsonAssetsWithADataProperty`,
  `FlaxProjectSettingsReaderTests.ReadAll_SkipsFilesLockedByAnotherProcess`.

## Content tools

### SWR-0300 Content search
- **Statement:** When the client calls `content_search`, FlaxMCP-Live shall return at most 100 `Content/` files that match the path part, type name and extension given.
- **Rationale:** The client finds assets without the editor.
- **Method:** test
- **Criteria:** `ContentToolsTests.SearchContent_FindsIndexedAsset`, `FlaxContentIndexTests.Search_ByPartialPath_FindsMatchingAsset`,
  `FlaxContentIndexTests.Search_ByTypeName_FindsMatchingAsset`, `FlaxContentIndexTests.Search_ByExtension_FindsMatchingAssets`,
  `FlaxContentIndexTests.Search_WithNoFilters_IndexesEveryFileIncludingUnparseableOnes`.

### SWR-0301 Asset headers
- **Statement:** FlaxMCP-Live shall read the ID and type name of a binary asset from its header, and give null for a header that it cannot read.
- **Rationale:** A wrong guess at an ID addresses the wrong asset.
- **Method:** test
- **Criteria:** `FlaxBinaryAssetHeaderReaderTests.TryRead_ParsesRealFlaxMaterialHeaderBytes`,
  `FlaxBinaryAssetHeaderReaderTests.TryRead_WithWrongMagic_ReturnsNull`,
  `FlaxBinaryAssetHeaderReaderTests.TryRead_WithEmptyTypeName_ReturnsNull`,
  `FlaxBinaryAssetHeaderReaderTests.TryRead_WithTruncatedFile_ReturnsNull`,
  `FlaxContentIndexTests.Search_WithNonStringIdField_StillIndexesFileWithNullMetadata`.

### SWR-0302 Asset by ID
- **Statement:** When the client calls `content_asset_info` or `content_resolve_guid` with an asset ID, FlaxMCP-Live shall return the asset's data or its path under `Content/`.
- **Rationale:** Tools and scenes refer to assets by ID.
- **Method:** test
- **Criteria:** `ContentToolsTests.GetAssetInfo_ResolvesKnownId`, `ContentToolsTests.ResolveGuid_ReturnsRelativePath`,
  `FlaxContentIndexTests.GetById_ResolvesRealAsset`.

### SWR-0303 Unknown asset ID
- **Statement:** If no asset has the given ID, then FlaxMCP-Live shall fail `content_asset_info` and `content_resolve_guid` with the ID in the message.
- **Rationale:** An empty result would read as an asset without data.
- **Method:** test
- **Criteria:** `ContentToolsTests.GetAssetInfo_WithUnknownId_ThrowsInvalidOperationException`,
  `ContentToolsTests.ResolveGuid_WithUnknownId_ThrowsInvalidOperationException`, `FlaxContentIndexTests.GetById_WithUnknownId_ReturnsNull`.

### SWR-0304 Material details
- **Statement:** When the client calls `content_material_details`, FlaxMCP-Live shall return the material's values, texture references, UV tiling and public parameters from the live editor.
- **Rationale:** The client checks a material before it assigns it.
- **Method:** test
- **Criteria:** `FlaxBridgeClientTests.GetMaterialDetailsAsync_SendsTypedRequest`, `live:material_details`.

### SWR-0305 Create a material
- **Statement:** When the client calls `content_create_material`, FlaxMCP-Live shall create and save an opaque surface material with the given colours, values and textures.
- **Rationale:** The client makes materials without the material editor.
- **Method:** test
- **Criteria:** `FlaxBridgeClientTests.CreateMaterialAsync_SendsTypedRequest`, `live:create_material`.

### SWR-0306 No overwrite
- **Statement:** If an asset exists at the path of a new material or material instance, then FlaxMCP-Live shall fail the tool and keep the existing asset.
- **Rationale:** A tool must not destroy an asset that the client did not name for deletion.
- **Method:** demonstration
- **Criteria:** `live:create_material_twice` fails the second call and the first material stays.

### SWR-0307 Material values
- **Statement:** If a material path is outside `Content/` or not a `.flax` file, or a value is outside 0 to 1, then FlaxMCP-Live shall fail.
- **Rationale:** A bad value makes an asset that renders wrong.
- **Method:** test
- **Criteria:** `ContentMaterialToolsTests.CreateTransparentMaterialAsync_WithoutFlaxPath_Throws`,
  `ContentMaterialToolsTests.CreateTransparentMaterialAsync_WithABadColor_Throws`.

### SWR-0308 Material instance
- **Statement:** When the client calls `content_create_material_instance`, FlaxMCP-Live shall create a material instance of the base material with all given parameter overrides, or none.
- **Rationale:** Variants of one material need no new material.
- **Method:** test
- **Criteria:** `FlaxBridgeClientTests.CreateMaterialInstanceAsync_SendsTypedRequest`, `live:create_material_instance`.

### SWR-0309 Instance parameter
- **Statement:** When the client calls `content_set_material_instance_parameter`, FlaxMCP-Live shall set one public parameter of the instance to a value of its type and save the asset.
- **Rationale:** The client tunes a variant without a new asset.
- **Method:** test
- **Criteria:** `FlaxBridgeClientTests.SetMaterialInstanceParameterAsync_SendsTypedRequest`, `live:set_material_instance_parameter`.

### SWR-0310 Transparent material
- **Statement:** When the client calls `content_create_material_transparent`, FlaxMCP-Live shall create a lit transparent material with public parameters `BaseColor`, `Opacity`, `Roughness` and `Refraction`.
- **Rationale:** Glass and water need blend mode Transparent, which `content_create_material` does not make.
- **Method:** test
- **Criteria:** `ContentMaterialToolsTests.CreateTransparentMaterialAsync_ForwardsTheValues`,
  `ContentMaterialToolsTests.CreateTransparentMaterialAsync_DefaultsToNoBending`,
  `FlaxBridgeClientLiveTests.CreateTransparentMaterialAsync_SendsTheRequestAndReadsTheResult`, `live:create_material_transparent`.

## Scene tools (files on disk)

### SWR-0400 Scene list
- **Statement:** When the client calls `scene_list`, FlaxMCP-Live shall return at most 100 `.scene` and `.prefab` files of `Content/`.
- **Rationale:** The client finds scenes without the editor.
- **Method:** test
- **Criteria:** `SceneToolsTests.ListScenes_FindsSceneFile`, `SceneToolsTests.ListScenes_CapsCombinedSceneAndPrefabCountAtListTop`.

### SWR-0401 Scene outline
- **Statement:** When the client calls `scene_outline`, FlaxMCP-Live shall build the saved file's actor tree from its parent links and list scripts apart from children.
- **Rationale:** The file order does not give the tree, and scripts are no actors.
- **Method:** test
- **Criteria:** `SceneToolsTests.GetSceneOutline_ReturnsActorTree`, `FlaxSceneReaderTests.ReadOutline_SeparatesScriptsFromChildActors`,
  `FlaxSceneReaderTests.ReadOutline_ActorWithAnEmptyVProperty_IsStillClassifiedAsAnActor`,
  `FlaxSceneReaderTests.ReadOutline_BuildsTreeFromParentIdRegardlessOfArrayOrder`,
  `FlaxSceneReaderTests.ReadOutline_WithDanglingParentId_TreatsItAsAnotherRoot`,
  `FlaxSceneReaderTests.ReadOutline_WithDuplicateActorId_KeepsFirstOccurrenceWithoutThrowing`.

### SWR-0402 Outline limits
- **Statement:** If a scene tree has more than 500 actors or 32 levels, then FlaxMCP-Live shall cut the outline there and set `Truncated`.
- **Rationale:** A large scene must not overflow the client's context.
- **Method:** test
- **Criteria:** `FlaxSceneReaderTests.ReadOutline_DeeperThanMaxDepth_IsTruncated`, `FlaxSceneReaderTests.ReadOutline_MoreNodesThanMaxItems_IsTruncated`.

### SWR-0403 Scene search
- **Statement:** When the client calls `scene_find_actor`, FlaxMCP-Live shall return at most 100 actors of the saved file that match the name part and the type name.
- **Rationale:** The client finds an actor without the editor.
- **Method:** test
- **Criteria:** `SceneToolsTests.FindActor_FiltersByName`, `FlaxSceneReaderTests.FindActors_FiltersByPartialNameAndExactTypeName`.

### SWR-0404 Bad scene file
- **Statement:** If the scene file is missing or is not valid JSON, then FlaxMCP-Live shall fail the scene tool with the reason.
- **Rationale:** An empty tree would read as an empty scene.
- **Method:** test
- **Criteria:** `SceneToolsTests.GetSceneOutline_WithMissingPath_ThrowsInvalidOperationException`,
  `SceneToolsTests.FindActor_WithMissingPath_ThrowsInvalidOperationException`,
  `FlaxSceneReaderTests.ReadOutline_WithMissingFile_Throws`, `FlaxSceneReaderTests.ReadOutline_WithMalformedJson_ThrowsInvalidOperationException`.

## Build tools

### SWR-0500 Script check
- **Statement:** When the client calls `build_check_scripts`, FlaxMCP-Live shall compile the script modules outside the editor and return the errors with file, line, column and code.
- **Rationale:** The check finds compile errors in less than 1 s, also while the editor plays.
- **Method:** test
- **Criteria:** `FlaxScriptCheckerTests.Read_SplitsOptionsSourcesAndPathsSharingALine`, `FlaxScriptCheckerTests.SarifReader_ReadsErrorsWarningsAndNotes`,
  `FlaxScriptCheckerTests.Check_OfCleanModules_PassesInDependencyOrder`,
  `FlaxScriptCheckerTests.Check_WithAnError_ReportsItStructuredAndSkipsTheDependents`,
  `FlaxScriptCheckerTests.Check_WithModulesThatReferenceEachOther_NamesTheModuleThatClosesTheCycle`,
  `FlaxScriptCheckerTests.Check_FindsAFileAddedSinceTheLastBuild`, `FlaxScriptCheckerTests.Check_WithoutAConfiguration_ReadsTheEditorsLastBuild`.

### SWR-0501 Check before a build
- **Statement:** If the project was never built, then FlaxMCP-Live shall report the script check as unavailable with the reason.
- **Rationale:** The check needs the compiler arguments of the last build.
- **Method:** test
- **Criteria:** `FlaxScriptCheckerTests.Check_WithoutResponseFiles_IsUnavailable`.

### SWR-0502 Headless compile
- **Statement:** When the client calls `build_compile_scripts`, FlaxMCP-Live shall compile the scripts in a headless editor within 2 min and return the compiler errors from its log.
- **Rationale:** The client compiles without a GUI editor.
- **Method:** test
- **Criteria:** `BuildToolsTests.ToOperationResult_WithCleanRun_ReportsSucceeded`,
  `BuildToolsTests.ToOperationResult_WithZeroExitCodeButNonZeroErrorCount_ReportsNotSucceeded`,
  `BuildToolsTests.ToOperationResult_WithTimeout_ReportsNotSucceeded`, `BuildToolsTests.ToOperationResult_FiltersOutWarnings`,
  `FlaxCompilerDiagnosticParserTests.Parse_WithRealBrokenScriptLog_ExtractsAllDiagnosticsInOrder`,
  `FlaxCompilerDiagnosticParserTests.Parse_WithRealBrokenScriptLog_ParsesFirstDiagnosticFieldsFromThePrefixedLine`,
  `FlaxCompilerDiagnosticParserTests.Parse_WithTwoNumberPositionForm_StillParses`,
  `FlaxCompilerDiagnosticParserTests.Parse_WithNoDiagnostics_ReturnsEmpty`,
  `FlaxCompilerDiagnosticParserTests.Parse_WithAParenthesizedPathSegment_StillFindsTheRealPositionMarker`,
  `FlaxCompilerDiagnosticParserTests.Parse_WithATrailingNulByteInsteadOfALineBreak_StripsItFromTheMessage`.

### SWR-0503 One editor a project
- **Statement:** If an editor session of the bound project runs, then FlaxMCP-Live shall refuse each headless editor run and name the running process.
- **Rationale:** Two editors on one `Cache/` folder corrupt the build.
- **Method:** test
- **Criteria:** `FlaxEditorSessionGuardTests.Acquire_WithNoExistingSession_Succeeds`,
  `FlaxEditorSessionGuardTests.Acquire_WhileAnotherSessionIsLiveForTheSameProject_ThrowsWithClearMessage`,
  `FlaxEditorSessionGuardTests.Acquire_ForADifferentProject_DoesNotConflict`, `FlaxEditorSessionGuardTests.Acquire_AfterLeaseIsDisposed_SucceedsAgain`,
  `FlaxEditorSessionGuardTests.Acquire_WithStaleHandshakeFromADeadProcess_TreatsItAsAvailableAndSucceeds`,
  `FlaxEditorSessionGuardTests.Acquire_WithMalformedHandshakeFile_TreatsItAsStaleAndSucceeds`.

### SWR-0504 Process time limit
- **Statement:** If a headless editor run exceeds its time limit, then FlaxMCP-Live shall stop the process and report the run as timed out.
- **Rationale:** A blocked editor must not hold the project.
- **Method:** test
- **Criteria:** `FlaxProcessRunnerTests.RunAsync_WithSuccessfulProcess_ReturnsExitCodeAndOutput`,
  `FlaxProcessRunnerTests.RunAsync_WithNonZeroExit_ReturnsThatExitCode`,
  `FlaxProcessRunnerTests.RunAsync_ExceedingTimeout_KillsProcessAndReportsTimedOut`,
  `FlaxProcessRunnerTests.RunAsync_WithCancelledToken_ThrowsAndKillsProcess`,
  `FlaxProcessRunnerTests.DrainAsync_WhenAStreamNeverReachesEof_ReturnsWithinTheGracePeriodInstead`,
  `FlaxProcessRunnerTests.DrainAsync_WhenBothStreamsCompletePromptly_ReturnsTheirContent`.

### SWR-0505 Game build job
- **Statement:** When the client calls `build_game`, FlaxMCP-Live shall start the build of the preset and target as a job and return the job at once.
- **Rationale:** A build takes minutes. The client must not wait in one call.
- **Method:** demonstration
- **Criteria:** `live:build_game_job` gets a job ID in less than 1 s, and `job_wait` gives the job's end state (with
  the editor open, the build refuses, see SWR-0503).

### SWR-0506 Project files and caches
- **Statement:** When the client calls `build_generate_projects` or `build_clear_cache`, FlaxMCP-Live shall run the headless editor with `-genprojectfiles` or `-clearcache`.
- **Rationale:** The client repairs the IDE files and the caches without the GUI.
- **Method:** inspection
- **Criteria:** `GenerateProjectsAsync` and `ClearCacheAsync` in `src/FlaxMcp/Tools/BuildTools.cs` pass these arguments.

## Log tools

### SWR-0600 Newest log
- **Statement:** FlaxMCP-Live shall read the newest file of `Logs/` as UTF-16, also while the editor writes to it.
- **Rationale:** The editor holds the active log open and writes UTF-16.
- **Method:** test
- **Criteria:** `FlaxLogReaderTests.FindLatestLogFile_WithMultipleLogs_ReturnsMostRecentlyWritten`,
  `FlaxLogReaderTests.FindLatestLogFile_WithAfterUtcFilter_IgnoresOlderLogs`, `FlaxLogReaderTests.FindLatestLogFile_WithNoLogsDirectory_ReturnsNull`,
  `FlaxLogReaderTests.ReadLog_WithUtf16LeByteOrderMark_DecodesWithoutMojibakeOrLeadingBomChar`,
  `FlaxLogReaderTests.ReadLog_WithoutByteOrderMark_StillDecodesAsUtf16Le`, `FlaxLogReaderTests.ReadLog_WhileWriterKeepsFileOpen_ReturnsAvailableContent`,
  `FlaxLogReaderTests.TryParseTotalErrors_WithZeroErrorsSummary_ReturnsZero`,
  `FlaxLogReaderTests.TryParseTotalErrors_WithNonZeroErrorsSummary_ReturnsThatCount`,
  `FlaxLogReaderTests.TryParseTotalErrors_WithoutASummaryLine_ReturnsNull`.

### SWR-0601 Log tail
- **Statement:** When the client calls `logs_tail`, FlaxMCP-Live shall return the last lines of the newest log, 200 by default and from 1 to 500.
- **Rationale:** The client reads the recent context of an event.
- **Method:** test
- **Criteria:** `LogToolsTests.GetLogsTail_ReturnsLastLinesFromTheMostRecentLogFile`, `LogToolsTests.GetLogsTail_ClampsAnOversizedLinesRequest`.

### SWR-0602 Log errors
- **Statement:** When the client calls `logs_errors`, FlaxMCP-Live shall return at most 100 lines of the newest log with the tag `[Error]` or `[Warning]`.
- **Rationale:** Shader, import and compiler failures show only in the log.
- **Method:** test
- **Criteria:** `LogToolsTests.GetLogErrors_ExtractsOnlyErrorAndWarningTaggedLines`.

### SWR-0603 No log
- **Statement:** If the project has no log file, then FlaxMCP-Live shall fail the log tool with the reason.
- **Rationale:** An empty answer would read as a clean log.
- **Method:** test
- **Criteria:** `LogToolsTests.GetLogsTail_WithNoLogFiles_Throws`, `LogShaderToolsTests.GetShaderErrors_WithNoLogFiles_Throws`.

### SWR-0604 Shader errors
- **Statement:** When the client calls `logs_shader_errors`, FlaxMCP-Live shall return the newest log's shader and material compile errors, each with its compiler lines.
- **Rationale:** A shader error is lost in a long log, and the compiler's lines have no time stamp.
- **Method:** test
- **Criteria:** `LogShaderToolsTests.GetShaderErrors_ReturnsEachErrorWithItsCompilerLines`,
  `LogShaderToolsTests.GetShaderErrors_IgnoresOtherErrors`, `LogShaderToolsTests.GetShaderErrors_KeepsTheNewest100`,
  `live:shader_errors` (an imported shader with an undeclared identifier gives its compiler line).

## Live editor: inspection

### SWR-0700 Live scene graph
- **Statement:** When the client calls `editor_scene_graph`, FlaxMCP-Live shall return each open scene's actor tree with unsaved changes, cut at 500 actors or 32 levels.
- **Rationale:** The live tree is the truth about the screen.
- **Method:** test
- **Criteria:** `EditorToolsTests.GetSceneGraphAsync_ReturnsBridgeResult`, `FlaxBridgeClientTests.GetSceneGraphAsync_ReturnsTypedLiveTree`, `live:scene_graph`.

### SWR-0701 Selection
- **Statement:** When the client calls `editor_get_selection` or `editor_set_selection`, FlaxMCP-Live shall return or replace the editor's actor selection.
- **Rationale:** The client and a person share the selection.
- **Method:** test
- **Criteria:** `EditorToolsTests.GetSelectionAsync_ReturnsBridgeResult`, `EditorToolsTests.SetSelectionAsync_ForwardsActorIds`,
  `FlaxBridgeClientTests.GetSelectionAsync_ReturnsTypedSelection`, `FlaxBridgeClientTests.SetSelectionAsync_SendsActorIdsAndReturnsTypedSelection`,
  `live:selection`.

### SWR-0702 Actor details
- **Statement:** When the client calls `editor_actor_details`, FlaxMCP-Live shall return the actor's identity, hierarchy, activation, layer, tags, transforms and scripts.
- **Rationale:** The client reads an actor before it changes it.
- **Method:** test
- **Criteria:** `EditorToolsTests.GetActorDetailsAsync_ForwardsActorId`, `FlaxBridgeClientTests.GetActorDetailsAsync_ReturnsTypedActorDetails`,
  `live:actor_details`.

### SWR-0703 Component details
- **Statement:** When the client calls `editor_static_model_details` or `editor_box_collider_details`, FlaxMCP-Live shall return the model reference, or the collider's size, centre and trigger mode.
- **Rationale:** The client reads a component before it changes it.
- **Method:** test
- **Criteria:** `EditorToolsTests.GetStaticModelDetailsAsync_ForwardsActorId`, `FlaxBridgeClientTests.StaticModelMethods_SendTypedRequests`,
  `live:component_details`.

### SWR-0704 Host status
- **Statement:** When the client calls `editor_host_status`, FlaxMCP-Live shall return the host's version, the plugin generation, the editor's memory and the count of old plugin load contexts.
- **Rationale:** Old load contexts that stay alive are a memory leak across reloads.
- **Method:** test
- **Criteria:** `EditorLiveToolsTests.GetHostStatusAsync_ForwardsCollect`, `FlaxBridgeClientLiveTests.GetHostStatusAsync_SendsCollect`.

## Live editor: changes

### SWR-0800 Create an actor
- **Statement:** When the client calls `editor_create_actor` with type `EmptyActor` or `StaticModel`, FlaxMCP-Live shall create the actor in the scene or under the parent with the transform.
- **Rationale:** The client builds a scene. Other types are added as components.
- **Method:** test
- **Criteria:** `EditorToolsTests.CreateActorAsync_ForwardsCreationRequest`, `FlaxBridgeClientTests.ActorCreationMethods_SendTypedRequests`,
  `live:create_actor`.

### SWR-0801 Duplicate an actor
- **Statement:** When the client calls `editor_duplicate_actor`, FlaxMCP-Live shall copy the actor with its children and scripts to the destination with the given world transform.
- **Rationale:** The client repeats an object without building it again.
- **Method:** test
- **Criteria:** `EditorToolsTests.DuplicateActorAsync_ForwardsDuplicationRequest`, `live:duplicate_actor`.

### SWR-0802 Transform
- **Statement:** When the client calls `editor_modify_actor`, FlaxMCP-Live shall replace the actor's whole world transform.
- **Rationale:** One call sets the position, the orientation and the scale together.
- **Method:** test
- **Criteria:** `EditorToolsTests.ModifyActorAsync_ForwardsActorIdAndTransform`,
  `FlaxBridgeClientTests.ModifyActorAsync_SendsTransformAndReturnsTypedActorDetails`, `live:modify_actor`.

### SWR-0803 Name and parent
- **Statement:** When the client calls `editor_rename_actor` or `editor_reparent_actor`, FlaxMCP-Live shall rename the actor or move it to the new parent or scene root.
- **Rationale:** The client keeps the hierarchy in order.
- **Method:** test
- **Criteria:** `EditorToolsTests.RenameActorAsync_ForwardsRenameRequest`, `EditorToolsTests.ReparentActorAsync_ForwardsDestinationAndTransformPolicy`,
  `FlaxBridgeClientTests.ActorHierarchyMethods_SendTypedRequests`, `live:rename_reparent`.

### SWR-0804 One destination
- **Statement:** If a duplicate or reparent request does not set exactly one of `sceneId` and `parentId`, then FlaxMCP-Live shall refuse it.
- **Rationale:** Two destinations, or none, are ambiguous.
- **Method:** demonstration
- **Criteria:** `live:two_destinations` fails with "Set exactly one of sceneId or parentId."

### SWR-0805 Delete an actor
- **Statement:** If `deleteDescendants` is false and the actor has children, then FlaxMCP-Live shall refuse `editor_delete_actor`.
- **Rationale:** A delete must not remove more than the client named.
- **Method:** test
- **Criteria:** `EditorToolsTests.DeleteActorAsync_ForwardsExplicitDescendantPolicy`,
  `FlaxBridgeClientTests.DeleteActorAsync_SendsExplicitScopeAndReturnsDeletedIds`, `live:delete_actor`.

### SWR-0806 Model and material slot
- **Statement:** When the client calls `editor_set_static_model` or `editor_set_static_model_material`, FlaxMCP-Live shall check the model, slot and material, then assign them.
- **Rationale:** A wrong asset type or slot breaks the render.
- **Method:** test
- **Criteria:** `EditorToolsTests.SetStaticModelAsync_ForwardsTypedModelRequest`,
  `EditorToolsTests.SetStaticModelMaterialAsync_ForwardsTypedMaterialRequest`, `FlaxBridgeClientTests.SetStaticModelMaterialAsync_SendsTypedRequest`,
  `live:assign_model_material`.

### SWR-0807 Box collider
- **Statement:** When the client calls `editor_create_box_collider` or `editor_set_box_collider`, FlaxMCP-Live shall create or change a box collider with the size, centre and trigger mode.
- **Rationale:** The client gives an object its physics shape.
- **Method:** test
- **Criteria:** `EditorToolsTests.CreateBoxColliderAsync_ForwardsTypedProperties`, `EditorToolsTests.SetBoxColliderAsync_ForwardsTypedProperties`,
  `live:box_collider`.

### SWR-0808 Undo history
- **Statement:** FlaxMCP-Live shall record each actor change of a live editor tool in edit mode as an Undo step of the editor.
- **Rationale:** A person can undo a change that the client made.
- **Method:** demonstration
- **Criteria:** `live:undo_records` finds a rename, a transform change and an added script each as the newest Undo step.

### SWR-0809 Save
- **Statement:** When the client calls `editor_save`, FlaxMCP-Live shall save every open scene and each changed asset, also the scene changes that the API made.
- **Rationale:** The editor does not mark API changes as edits, so its own save skips them.
- **Method:** test
- **Criteria:** `EditorToolsTests.SaveAsync_ReturnsBridgeResult`, `FlaxBridgeClientTests.SaveAsync_ReturnsTypedSaveResult`, `live:save`.

### SWR-0811 Saved on return
- **Statement:** When `editor_save` returns, FlaxMCP-Live shall have written every open scene to its file.
- **Rationale:** A client reads, commits or copies the file right after the call. A later write gives it the old file.
- **Method:** demonstration
- **Criteria:** `live:save_on_return` finds each of 10 new actors in the scene file at the moment `editor_save`
  returns.

### SWR-0810 No save during play
- **Statement:** While the editor plays, FlaxMCP-Live shall refuse `editor_save`.
- **Rationale:** A save during play writes the actors that scripts made at run time.
- **Method:** demonstration
- **Criteria:** `live:save_during_play` fails and the scene file does not change.

## Live editor: session

### SWR-0900 Compile and reload
- **Statement:** When the client calls `editor_compile`, FlaxMCP-Live shall check the scripts first, then compile in the editor and return after the editor reloads and settles.
- **Rationale:** The next call must meet the new code, and a failed check leaves the editor alone.
- **Method:** test
- **Criteria:** `EditorLiveToolsTests.CompileAsync_ReturnsBridgeResult`, `FlaxCheckedCompileTests.FailedCheck_ReturnsItsErrorsAndLeavesTheEditorAlone`,
  `FlaxCheckedCompileTests.PassedCheck_GoesOnToTheEditorsCompile`, `FlaxCheckedCompileTests.UnavailableCheck_SaysWhyAndCompilesInTheEditor`,
  `FlaxBridgeClientLiveTests.CompileAsync_WhenTheBridgeReloads_ReportsReloaded`,
  `FlaxBridgeClientLiveTests.CompileAsync_WhenTheEditorCompilesAgainOnItsOwn_WaitsForTheSecondReload`,
  `FlaxBridgeClientLiveTests.CompileAsync_WhenTheCompileFails_ReportsTheLogsErrors`,
  `FlaxBridgeClientLiveTests.CompileAsync_WhenPollingMeetsTheReload_ReportsReloaded`.

### SWR-0901 Open a scene
- **Statement:** When the client calls `editor_open_scene` in edit mode, FlaxMCP-Live shall open the scene and return after it loads.
- **Rationale:** The next call must meet the loaded scene.
- **Method:** test
- **Criteria:** `EditorLiveToolsTests.OpenSceneAsync_ForwardsPath`, `live:open_scene`, `live:open_sample`.

### SWR-0902 Play mode
- **Statement:** When the client calls `editor_play_mode`, FlaxMCP-Live shall start, stop, pause or resume play and return when the editor reaches that state, within 30 s.
- **Rationale:** A heavy scene takes seconds to load.
- **Method:** test
- **Criteria:** `EditorToolsTests.SetPlayModeAsync_ForwardsAction`, `FlaxBridgeClientTests.SetPlayModeAsync_SendsActionAndReturnsTypedResult`,
  `FlaxBridgeClientLiveTests.SetPlayModeAsync_PollsUntilTheEditorReachesTheState`,
  `FlaxBridgeClientLiveTests.SetPlayModeAsync_WithUnknownAction_ThrowsClientVisibleError`.

### SWR-0903 Viewport screenshot
- **Statement:** When `editor_screenshot` returns, FlaxMCP-Live shall have written the visible Scene viewport to the given `.png` file.
- **Rationale:** A result payload does not show the render. A client reads the file right after the call.
- **Method:** test
- **Criteria:** `EditorToolsTests.CaptureScreenshotAsync_ForwardsResolvedPngPath`. `live:screenshot` reads a complete PNG
  (signature first, `IEND` chunk last) at the moment each of 5 calls on the same path returns.

### SWR-0904 Screenshot path
- **Statement:** If a screenshot path does not end in `.png` or its folder does not exist, then FlaxMCP-Live shall fail the screenshot tool.
- **Rationale:** A file that nobody finds is a silent failure.
- **Method:** test
- **Criteria:** `EditorToolsTests.CaptureScreenshotAsync_WithInvalidPath_Throws`, `EditorToolsTests.CaptureScreenshotAsync_WithMissingDirectory_Throws`,
  `EditorScreenshotToolsTests.CaptureCameraScreenshotAsync_WithoutPng_Throws`,
  `EditorScreenshotToolsTests.CaptureCameraScreenshotAsync_WithAMissingFolder_Throws`.

### SWR-0905 Camera screenshot
- **Statement:** When the client calls `editor_camera_screenshot`, FlaxMCP-Live shall render the camera into its own target of 16 to 8192 pixels a side and save a PNG.
- **Rationale:** The picture must not depend on the editor window, which can be covered or minimised.
- **Method:** test
- **Criteria:** `EditorScreenshotToolsTests.CaptureCameraScreenshotAsync_ForwardsTheResolvedRequest`,
  `EditorScreenshotToolsTests.CaptureCameraScreenshotAsync_WithAnEmptyCamera_SendsNull`,
  `FlaxBridgeClientLiveTests.CaptureCameraScreenshotAsync_SendsTheRequestAndReadsTheResult`, `live:camera_screenshot`.

### SWR-0906 Run C#
- **Statement:** When the client calls `editor_execute_csharp`, FlaxMCP-Live shall compile the code as a method body and run it on the editor's main thread.
- **Rationale:** The snippet covers work that no typed tool does.
- **Method:** test
- **Criteria:** `EditorToolsTests.ExecuteCSharpAsync_ForwardsCode`, `FlaxBridgeClientTests.ExecuteCSharpAsync_SendsCodeAndReturnsTypedResult`,
  `live:execute_csharp`.

### SWR-0907 Open with unsaved changes
- **Statement:** If an open scene has unsaved changes, then FlaxMCP-Live shall refuse `editor_open_scene` with the reason.
- **Rationale:** The editor asks about unsaved changes in a modal dialog, which blocks every later request.
- **Method:** demonstration
- **Criteria:** `live:open_unsaved` (an actor added to the open scene: the open fails, and the editor still answers).

## Live editor: objects

### SWR-1000 Find actors
- **Statement:** When the client calls `editor_find_actors`, FlaxMCP-Live shall return at most `limit` (1 to 500) live actors that match the name, actor type and script type.
- **Rationale:** The client finds an actor without the whole tree.
- **Method:** test
- **Criteria:** `EditorObjectToolsTests.FindActorsAsync_ForwardsTheFilters`, `EditorObjectToolsTests.FindActorsAsync_WithALimitOutOfRange_Throws`,
  `live:find_actors`.

### SWR-1001 Read a member
- **Statement:** When the client calls `editor_get_member`, FlaxMCP-Live shall read the field or property at the dotted path of the actor or of its script.
- **Rationale:** The client reads game state without a snippet.
- **Method:** test
- **Criteria:** `EditorObjectToolsTests.GetMemberAsync_WithoutMember_Throws`, `live:get_member`.

### SWR-1002 Write a member
- **Statement:** When the client calls `editor_set_member`, FlaxMCP-Live shall write the JSON value to the member at the dotted path and return the value read back.
- **Rationale:** The client changes game state without a snippet.
- **Method:** test
- **Criteria:** `EditorObjectToolsTests.SetMemberAsync_ForwardsTheJsonValue`, `live:set_member`.

### SWR-1003 Call a method
- **Statement:** When the client calls `editor_invoke_method`, FlaxMCP-Live shall call the named method with the JSON arguments converted to its parameter types.
- **Rationale:** The client calls game code without a snippet.
- **Method:** test
- **Criteria:** `EditorObjectToolsTests.InvokeMethodAsync_WithoutArgs_SendsAnEmptyArray`,
  `EditorObjectToolsTests.InvokeMethodAsync_WithoutArgs_SendsArgumentsThatOutliveTheCall`, `live:invoke_method`.

### SWR-1004 Add a script
- **Statement:** When the client calls `editor_add_script`, FlaxMCP-Live shall add a script of the type to the actor, unless the actor has one.
- **Rationale:** The client gives an actor behaviour.
- **Method:** demonstration
- **Criteria:** `live:add_script` adds one script, and a second call adds none.

## Events

### SWR-1100 Event record
- **Statement:** The bridge host shall record the editor's last 4096 events: managed log lines, exceptions, compiles, reloads, play changes, scene loads and saves.
- **Rationale:** The client reads what happened without a poll of the editor.
- **Method:** test
- **Criteria:** `BridgeEventRingTests.Read_ReturnsTheEventsAfterTheSequenceInOrder`, `BridgeEventRingTests.Read_FiltersByKindAndStopsAtMax`,
  `BridgeEventRingTests.Read_AfterTheRingWrapped_ReportsTruncationAndTheOldestHeld`, `BridgeEventRingTests.Read_OfAnEmptyRing_IsEmpty`,
  `BridgeEventRingTests.Append_WithoutWaiters_AllocatesNothing`, `BridgeHostServerTests.EventsSince_WithoutPlugin_ReturnsTheRecordedEvents`.

### SWR-1101 Read events
- **Statement:** When the client calls `editor_events`, FlaxMCP-Live shall return the events after the sequence number, of the given kinds, 1 to 500.
- **Rationale:** The client reads the events since its last call.
- **Method:** test
- **Criteria:** `EditorEventToolsTests.GetEventsAsync_ForwardsTheQueryInMilliseconds`,
  `BridgeHostServerTests.EventsSince_WithAnUnknownKind_FailsWithInvalidRequest`.

### SWR-1102 Wait for an event
- **Statement:** When the client calls `editor_wait_for`, FlaxMCP-Live shall return the first event of the kind and text, or a timeout result within 600 s.
- **Rationale:** The client waits for an event without sleeps or polls.
- **Method:** test
- **Criteria:** `EditorEventToolsTests.WaitForAsync_ForwardsKindTextAndTimeout`, `EditorEventToolsTests.WaitForAsync_LongerThanTenMinutes_Throws`,
  `BridgeEventRingTests.WaitAsync_SkipsEventsThatDoNotMatch`, `BridgeEventRingTests.WaitAsync_WithoutAMatch_ReturnsEmptyAfterTheWait`,
  `BridgeHostServerTests.EventsWait_ReturnsWhenAMatchingEventIsRecorded`,
  `FlaxBridgeClientLiveTests.WaitForEventAsync_SkipsEventsWithoutTheTextAndReturnsTheMatch`.

## Jobs

### SWR-1200 Jobs
- **Statement:** FlaxMCP-Live shall run each long operation as a job with a state, a result or a failure reason, and its latest progress message.
- **Rationale:** The client follows long work without a blocked call.
- **Method:** test
- **Criteria:** `FlaxJobManagerTests.Job_ThatSucceeds_ReportsItsResult`, `FlaxJobManagerTests.Job_ThatThrows_ReportsFailedWithTheMessage`,
  `FlaxJobManagerTests.Status_OfAnUnknownJob_Throws`.

### SWR-1201 One editor job
- **Statement:** If an editor job runs, then FlaxMCP-Live shall refuse a second editor job with `job_conflict` and the running job's ID.
- **Rationale:** The editor does one compile, play change or scene load at a time.
- **Method:** test
- **Criteria:** `FlaxJobManagerTests.ExclusiveJob_WhileAnotherRuns_FailsWithJobConflict`,
  `FlaxJobManagerTests.NonExclusiveJob_RunsBesideAnExclusiveOne`.

### SWR-1202 Start an editor job
- **Statement:** When the client calls `editor_job_start` with `compile`, a play action or `open_scene`, FlaxMCP-Live shall start that operation as a job and return its ID.
- **Rationale:** The client does other work while the editor works.
- **Method:** test
- **Criteria:** `JobToolsTests.StartEditorJob_Compile_RunsTheCompileAsAJob`, `JobToolsTests.StartEditorJob_WithAnUnknownKind_ListsTheKinds`,
  `JobToolsTests.StartEditorJob_OpenSceneWithoutPath_Throws`.

### SWR-1203 Wait for a job
- **Statement:** When the client calls `job_wait`, FlaxMCP-Live shall send each progress message as a notification and return the job's state within 1800 s.
- **Rationale:** The client sees the progress of long work.
- **Method:** test
- **Criteria:** `FlaxJobManagerTests.Wait_ThatTimesOut_ReturnsRunningWithTheLatestMessage`,
  `FlaxJobManagerTests.Wait_ForwardsEachNewProgressMessage`, `JobToolsTests.WaitAsync_LongerThanThirtyMinutes_Throws`.

## Game commands

### SWR-1300 Register a command
- **Statement:** The bridge shall let game code register a command with a unique name and a description, until the game disposes the registration.
- **Rationale:** The game offers its own test functions to the client.
- **Method:** test
- **Criteria:** `GameCommandsTests.Register_ListsAndFindsTheCommandUntilDisposed`, `GameCommandsTests.Register_TheSameNameTwice_Throws`,
  `GameCommandsTests.Register_ALowercaseDigitDashName_Works`, `GameCommandsTests.Register_WithoutDescription_Throws`,
  `GameCommandsTests.Register_NamesTheTypeThatWroteTheLambda`.

### SWR-1301 List commands
- **Statement:** When the client calls `game_commands`, FlaxMCP-Live shall list the registered commands by name, with each description and the registering type.
- **Rationale:** The client finds the commands of the running game.
- **Method:** test
- **Criteria:** `GameToolsTests.ListGameCommandsAsync_ReturnsTheBridgesList`, `GameCommandsTests.List_IsSortedByName`.

### SWR-1302 Run a command
- **Statement:** When the client calls `game_command`, FlaxMCP-Live shall run the command on the main thread with the argument string and return its text.
- **Rationale:** The client drives the game.
- **Method:** test
- **Criteria:** `GameToolsTests.RunGameCommandAsync_ForwardsNameAndArgs`, `GameToolsTests.RunGameCommandAsync_WithoutName_Throws`,
  `FlaxBridgeClientLiveTests.RunGameCommandAsync_WithAnUnknownName_ReportsUnknownCommand`.

## Live editor: profiling

### SWR-1400 Frame statistics
- **Statement:** When the client calls `editor_frame_stats`, FlaxMCP-Live shall return the mean and largest update, physics, draw and GPU times, the draw calls and the memory.
- **Rationale:** The client sees where a frame spends its time before it changes the scene. The physics time counts
  only the frames with a time above 0 ms. For the other frames, the engine reports about -16.65 ms (minus one 60 Hz
  step).
- **Method:** test
- **Criteria:** `EditorProfileToolsTests.GetFrameStatsAsync_ForwardsTheFrameCount`,
  `FlaxBridgeClientProfileTests.GetFrameStatsAsync_SendsFramesAndReadsTheStats`, `live:frame_stats` (the sample scene
  gives draw calls and a GPU time above 0 ms, and no time below 0 ms).

### SWR-1401 GPU passes
- **Statement:** When the client calls `editor_gpu_profile`, FlaxMCP-Live shall return the mean GPU time of each render pass to two levels below the frame, slowest first.
- **Rationale:** The frame's GPU time alone does not tell which pass to make cheaper.
- **Method:** test
- **Criteria:** `EditorProfileToolsTests.GetGpuProfileAsync_ForwardsFramesAndTop`,
  `FlaxBridgeClientProfileTests.GetGpuProfileAsync_SendsFramesAndTopAndReadsThePasses`, `live:gpu_profile` (the passes
  one level below the frame add up to the frame's GPU time within 10 %).

### SWR-1402 Profile time limit
- **Statement:** FlaxMCP-Live shall end a profile at the requested frame count or after 3 s, at the first of the two, and return the frames sampled.
- **Rationale:** An editor without focus draws about 15 frames a second, and a request has 5 s.
- **Method:** demonstration
- **Criteria:** `live:profile_time_limit` (300 frames requested: the tool returns within 4 s, and with fewer than 300
  frames its sampling took at least 2.9 s).

### SWR-1403 Profiler state
- **Statement:** When a profile ends, FlaxMCP-Live shall set the engine profiler back to its state before the profile.
- **Rationale:** The profiler costs frame time, and the person decides when it runs.
- **Method:** demonstration
- **Criteria:** `live:frame_stats` (the profiler is off before and after the call).

### SWR-1404 Profile arguments
- **Statement:** If `frames` is outside 1 to 300 or `top` is outside 1 to 100, then FlaxMCP-Live shall fail the profile tool with the range.
- **Rationale:** A wrong count is a mistake of the client, not a request for a default.
- **Method:** test
- **Criteria:** `EditorProfileToolsTests.GetFrameStatsAsync_OutOfRange_Throws`, `EditorProfileToolsTests.GetGpuProfileAsync_OutOfRange_Throws`.

### SWR-1405 Profile without a GPU
- **Statement:** If the editor runs headless, then FlaxMCP-Live shall fail `editor_frame_stats` and `editor_gpu_profile` with the reason.
- **Rationale:** A headless editor draws nothing, so its GPU times would read as free frames.
- **Method:** inspection
- **Criteria:** `PipeBridgeServer.Profile.cs`, method StartProfile: it checks Engine.IsHeadless before the profiler starts.

## Live editor: control

### SWR-1500 Undo
- **Statement:** When the client calls `editor_undo`, FlaxMCP-Live shall undo the newest editor action and return its name and the counts of undo and redo steps.
- **Rationale:** The client takes back its own mistake, as a person does with Ctrl+Z.
- **Method:** test
- **Criteria:** `EditorControlToolsTests.UndoAsync_ReturnsTheBridgeResult`, `FlaxBridgeClientControlTests.UndoAndRedo_SendTheirMethods`,
  `live:undo_redo` (a moved actor is back at its old position).

### SWR-1501 Redo
- **Statement:** When the client calls `editor_redo`, FlaxMCP-Live shall redo the newest undone action and return its name and the counts of undo and redo steps.
- **Rationale:** The client restores an action that it undid.
- **Method:** test
- **Criteria:** `EditorControlToolsTests.RedoAsync_ReturnsTheBridgeResult`, `FlaxBridgeClientControlTests.UndoAndRedo_SendTheirMethods`,
  `live:undo_redo` (the actor is at its new position again).

### SWR-1502 Nothing to undo
- **Statement:** If the editor has no action to undo or to redo, then FlaxMCP-Live shall fail `editor_undo` or `editor_redo` with the reason.
- **Rationale:** A call that does nothing must not read as a done undo.
- **Method:** demonstration
- **Criteria:** `live:undo_redo` (a redo after the last redo fails).

### SWR-1503 No undo during play
- **Statement:** While the editor plays, FlaxMCP-Live shall refuse `editor_undo` and `editor_redo`.
- **Rationale:** An undo during play changes the edit-time scene under the running game.
- **Method:** demonstration
- **Criteria:** `live:undo_during_play`.

### SWR-1504 Read the viewport
- **Statement:** When the client calls `editor_get_viewport`, FlaxMCP-Live shall return the Scene viewport's position, yaw, pitch, view direction and field of view.
- **Rationale:** The client knows what a screenshot of the viewport shows.
- **Method:** test
- **Criteria:** `EditorControlToolsTests.GetViewportAsync_ReturnsTheBridgeResult`, `FlaxBridgeClientControlTests.SetViewportAsync_SendsTheViewAndReadsIt`,
  `live:viewport`.

### SWR-1505 Move the viewport
- **Statement:** When the client calls `editor_set_viewport`, FlaxMCP-Live shall move the Scene viewport to the given position, yaw and pitch, each optional, and return the new view.
- **Rationale:** The client frames a view before a screenshot.
- **Method:** test
- **Criteria:** `EditorControlToolsTests.SetViewportAsync_ForwardsTheGivenValues`, `FlaxBridgeClientControlTests.SetViewportAsync_SendsTheViewAndReadsIt`,
  `live:viewport` (a position 50 km from the origin reads back within 1 mm).

### SWR-1506 Viewport values
- **Statement:** If a viewport value is not finite or the pitch is outside -90 to 90 degrees, then FlaxMCP-Live shall fail `editor_set_viewport` with the value.
- **Rationale:** A wrong value would put the camera at no place.
- **Method:** test
- **Criteria:** `EditorControlToolsTests.SetViewportAsync_WithAWrongValue_Throws`.

### SWR-1507 Focus an actor
- **Statement:** When the client calls `editor_focus_actor`, FlaxMCP-Live shall move the Scene viewport until it shows the actor, and return the new view.
- **Rationale:** The client looks at the actor that it changed.
- **Method:** test
- **Criteria:** `EditorControlToolsTests.FocusActorAsync_ForwardsTheActorId`, `live:focus_actor` (the view direction points at
  the actor's centre within 10 degrees).

### SWR-1508 List the windows
- **Statement:** When the client calls `editor_windows`, FlaxMCP-Live shall list the editor's windows with title, type, and whether each is selected, hidden and docked.
- **Rationale:** A screenshot of the editor shows the selected tabs only.
- **Method:** test
- **Criteria:** `EditorControlToolsTests.ListWindowsAsync_ReturnsTheBridgeResult`, `FlaxBridgeClientControlTests.ListWindowsAsync_ReadsTheWindows`,
  `live:windows`.

### SWR-1509 Select a window
- **Statement:** When the client calls `editor_select_window` with a title, FlaxMCP-Live shall show and select the tab of the window with that title.
- **Rationale:** The Scene tab must be selected before `editor_screenshot`.
- **Method:** test
- **Criteria:** `EditorControlToolsTests.SelectWindowAsync_ForwardsTheTitle`, `live:windows` (the Game window, then the
  Scene window, is selected).

### SWR-1510 Window title
- **Statement:** If no window or more than one window has the title, then FlaxMCP-Live shall fail `editor_select_window` and list the titles.
- **Rationale:** The client then picks a title that names one window.
- **Method:** demonstration
- **Criteria:** `live:windows` (an unknown title fails with the list).

## Live editor: scenes

### SWR-1600 Create a scene
- **Statement:** When the client calls `editor_create_scene`, FlaxMCP-Live shall write a new scene file with a sun and a sky and return its id.
- **Rationale:** The client starts a level without a person at the editor.
- **Method:** test
- **Criteria:** `EditorSceneToolsTests.CreateSceneAsync_ForwardsThePath`, `FlaxBridgeClientSceneTests.CreateSceneAsync_SendsThePathAndReadsTheId`,
  `live:scenes` (the new scene loads, and its actors include a light and a sky).

### SWR-1601 New asset path
- **Statement:** If a new scene or prefab path does not end in `.scene` or `.prefab`, is outside Content, or exists, then FlaxMCP-Live shall fail the tool.
- **Rationale:** A file outside Content is not an asset, and a write over a file loses it. The failure names the path.
- **Method:** test
- **Criteria:** `EditorSceneToolsTests.CreateSceneAsync_WithoutSceneExtension_Throws`, `EditorActorToolsTests.CreatePrefabAsync_WithoutPrefabExtension_Throws`,
  `live:scenes` (a path that exists fails).

### SWR-1602 Load a scene additively
- **Statement:** When the client calls `editor_load_scene_additive`, FlaxMCP-Live shall load the scene next to the open scenes and return after it loads.
- **Rationale:** A level of several scenes needs them open together.
- **Method:** test
- **Criteria:** `EditorSceneToolsTests.LoadSceneAdditiveAsync_ForwardsThePath`, `live:scenes` (two scenes are open).

### SWR-1603 Unload a scene
- **Statement:** When the client calls `editor_unload_scene`, FlaxMCP-Live shall unload the scene and return the scenes that stay open.
- **Rationale:** The client closes a scene that it does not need.
- **Method:** test
- **Criteria:** `EditorSceneToolsTests.UnloadSceneAsync_ForwardsTheSceneId`, `FlaxBridgeClientSceneTests.UnloadSceneAsync_SendsTheIdAndReadsTheScenes`,
  `live:scenes`.

### SWR-1604 Unload with unsaved changes
- **Statement:** If the scene to unload has unsaved changes, then FlaxMCP-Live shall refuse `editor_unload_scene` with the reason.
- **Rationale:** An unload would lose the changes, or the editor would block on its question.
- **Method:** demonstration
- **Criteria:** `live:scenes` (an actor added to the second scene: the unload fails until `editor_save`).

### SWR-1605 Save a scene as
- **Statement:** When the client calls `editor_save_scene_as`, FlaxMCP-Live shall save the scene, copy it with a new id to the path, and open the copy instead.
- **Rationale:** The client works on a copy and keeps the original.
- **Method:** test
- **Criteria:** `EditorSceneToolsTests.SaveSceneAsAsync_ForwardsTheIdAndPath`, `live:save_scene_as` (the copy is open with a new id, the
  original is closed, and its file is unchanged after the save).

### SWR-1606 No scene change during play
- **Statement:** While the editor plays, FlaxMCP-Live shall refuse `editor_load_scene_additive`, `editor_unload_scene` and `editor_save_scene_as`.
- **Rationale:** The editor changes the play-time copies of the scenes during play.
- **Method:** inspection
- **Criteria:** `PipeBridgeServer.Scenes.cs`, method RequireOpenSceneForChange, and `PipeBridgeServer.Live.cs`, method
  RequestOpenScene: each checks the play mode first.

## Live editor: actors and prefabs

### SWR-1700 Actor tag
- **Statement:** When the client calls `editor_set_actor_tag`, FlaxMCP-Live shall add or remove one of the project's tags on the actor and record an Undo step.
- **Rationale:** Game code finds actors by tag.
- **Method:** test
- **Criteria:** `EditorActorToolsTests.SetActorTagAsync_ForwardsTheTagAndAction`, `EditorActorToolsTests.SetActorTagAsync_WithAWrongAction_Throws`,
  `live:actor_tag` (added, then removed, each the newest Undo step).

### SWR-1701 Unknown tag
- **Statement:** If the tag is not in the project's tag list, then FlaxMCP-Live shall fail `editor_set_actor_tag` and list the project's tags.
- **Rationale:** A tag that the project does not define does not survive a reload of the settings.
- **Method:** demonstration
- **Criteria:** `live:actor_tag` (an unknown tag fails with the list).

### SWR-1702 Remove a script
- **Statement:** When the client calls `editor_remove_script`, FlaxMCP-Live shall remove the actor's script of the given type and record the editor's own Undo step for it.
- **Rationale:** The client takes back a script that it added, and a person can undo the removal.
- **Method:** test
- **Criteria:** `EditorActorToolsTests.RemoveScriptAsync_ForwardsTheType`, `live:remove_script` (removed, then back after `editor_undo`).

### SWR-1703 Create a collider
- **Statement:** When the client calls `editor_create_collider`, FlaxMCP-Live shall create a sphere, capsule or mesh collider under the actor and record an Undo step.
- **Rationale:** The client gives an actor collision without a person at the editor.
- **Method:** test
- **Criteria:** `EditorActorToolsTests.CreateColliderAsync_ForwardsTheShape`, `FlaxBridgeClientActorTests.CreateColliderAsync_SendsTheShapeAndReadsTheActor`,
  `live:colliders` (each shape under the cube, with its size).

### SWR-1704 Collider values
- **Statement:** If a collider's radius is not above 0, its height is below 0, or a mesh has no collision data, then FlaxMCP-Live shall fail.
- **Rationale:** A collider without a size or a shape collides with nothing. The failure names the value.
- **Method:** test
- **Criteria:** `EditorActorToolsTests.CreateColliderAsync_WithAWrongSize_Throws`, `live:colliders` (a mesh collider without collision data fails).

### SWR-1705 Spawn a prefab
- **Statement:** When the client calls `editor_spawn_prefab`, FlaxMCP-Live shall spawn a linked instance of the prefab at the transform and record an Undo step.
- **Rationale:** A level is built from prefabs.
- **Method:** test
- **Criteria:** `EditorActorToolsTests.SpawnPrefabAsync_ForwardsTheRequest`, `FlaxBridgeClientActorTests.SpawnPrefabAsync_SendsThePrefabAndReadsTheInstance`,
  `live:prefabs` (the instance has the prefab's id as its link).

### SWR-1706 Create a prefab
- **Statement:** When the client calls `editor_create_prefab`, FlaxMCP-Live shall write a prefab of the actor and its children at the path and link the actor to it.
- **Rationale:** The client turns a built actor into a part that it can place again.
- **Method:** test
- **Criteria:** `EditorActorToolsTests.CreatePrefabAsync_ForwardsThePath`, `live:prefabs` (the prefab file exists, and the actor links to it).

## Live editor: content and import

### SWR-1800 Create a folder
- **Statement:** When the client calls `content_create_folder` with a new path below Content, FlaxMCP-Live shall create the folder and return when the editor knows it.
- **Rationale:** The client sorts its assets before it imports or moves them.
- **Method:** test
- **Criteria:** `ContentEditToolsTests.CreateFolderAsync_ForwardsThePath`, `live:content_folders`.

### SWR-1801 Move an asset
- **Statement:** When the client calls `content_move`, FlaxMCP-Live shall move the asset or folder to the new path through the editor's content database.
- **Rationale:** The content database keeps the asset ids and the references. A plain file move breaks them.
- **Method:** test
- **Criteria:** `ContentEditToolsTests.MoveAsync_ForwardsBothPaths`, `live:content_folders` (a material moved into a folder and
  back keeps its id).

### SWR-1802 Move checks
- **Statement:** If the target exists, its folder is missing, or a path lies outside Content, then FlaxMCP-Live shall fail `content_move` with the reason.
- **Rationale:** The editor answers these cases with a message box, which blocks every later request.
- **Method:** demonstration
- **Criteria:** `live:content_folders` (a target that exists and a missing folder each fail, and the editor still answers).

### SWR-1803 Delete an asset
- **Statement:** When the client calls `content_delete`, FlaxMCP-Live shall delete the asset or folder through the editor's content database and return when its file is gone.
- **Rationale:** The content database closes the asset before its file goes.
- **Method:** test
- **Criteria:** `ContentEditToolsTests.DeleteAsync_ForwardsRecursive`, `live:content_delete`.

### SWR-1804 Delete checks
- **Statement:** If the path is the Content folder itself, or a folder with content and `recursive` is false, then FlaxMCP-Live shall fail `content_delete`.
- **Rationale:** A delete of many assets needs the client's explicit word.
- **Method:** demonstration
- **Criteria:** `live:content_delete` (a folder with an asset fails without `recursive`, and goes with it).

### SWR-1805 Import files
- **Statement:** When the client calls `editor_import_assets`, FlaxMCP-Live shall start the import of the files into a folder below Content and return a job id at once.
- **Rationale:** An import can take longer than the 5 s that one request has.
- **Method:** test
- **Criteria:** `EditorImportToolsTests.ImportAssetsAsync_ForwardsTheFiles`, `EditorImportToolsTests.ImportAssetsAsync_WithoutFiles_Throws`,
  `FlaxBridgeClientContentTests.ImportAssetsAsync_SendsTheFilesAndReadsTheJob`, `live:import`.

### SWR-1810 Texture type
- **Statement:** Where the client gives `textureType`, FlaxMCP-Live shall import the texture files with that type, and with sRGB for the color types.
- **Rationale:** The engine's default is RGB: a PNG with alpha loses its alpha channel. Files that are not textures keep their defaults.
- **Method:** test
- **Criteria:** `EditorImportToolsTests.ImportAssetsAsync_WithAWrongTextureType_Throws`, `live:import` (a PNG with alpha becomes BC1
  without a type and a texture with an alpha format with `ColorRGBA`).

### SWR-1806 Import status
- **Statement:** When the client calls `editor_import_status`, FlaxMCP-Live shall return the job's state and, for each file, its asset path or its failure.
- **Rationale:** The client knows when the assets are there, and which file failed.
- **Method:** test
- **Criteria:** `EditorImportToolsTests.ImportStatusAsync_ForwardsTheJobId`, `FlaxBridgeClientContentTests.ImportStatusAsync_ReadsEachFile`,
  `live:import`.

### SWR-1807 Reimport
- **Statement:** When the client calls `content_reimport`, FlaxMCP-Live shall import the asset again from its source file and return a job id for `editor_import_status`.
- **Rationale:** The client changes a source file and updates its asset.
- **Method:** test
- **Criteria:** `ContentEditToolsTests.ReimportAsync_ForwardsThePath`, `live:reimport`.

### SWR-1808 Reimport source
- **Statement:** If the asset has no source file, or the source file is missing, then FlaxMCP-Live shall fail `content_reimport` with the path.
- **Rationale:** The editor would ask for the file in a dialog, or would skip the asset with a warning only.
- **Method:** demonstration
- **Criteria:** `live:reimport` (a material, which has no source file, fails).

### SWR-1809 Content edits in the editor's state
- **Statement:** While the editor cannot edit content, as it builds lighting or scenes or changes scenes, FlaxMCP-Live shall refuse the content tools.
- **Rationale:** The editor's own content commands are off in those states. During play they are on (measured), so the tools are too.
- **Method:** inspection
- **Criteria:** `PipeBridgeServer.Content.cs`, method RequireContentEditable: each content and import change checks the editor
  state's CanEditContent first.

## Live editor: world queries

### SWR-1900 Raycast
- **Statement:** When the client calls `editor_raycast`, FlaxMCP-Live shall cast a ray in the editor's physics scene and return the first hit, or that nothing was hit.
- **Rationale:** The client places an object on the ground, or checks a line of sight, in edit mode.
- **Method:** test
- **Criteria:** `EditorWorldToolsTests.RaycastAsync_ForwardsTheRay`, `FlaxBridgeClientWorldTests.RaycastAsync_SendsTheRayAndReadsTheHit`,
  `live:world_queries` (a ray down hits the terrain at the height that `editor_terrain_height` gives, within 1 cm).

### SWR-1901 Overlap
- **Statement:** When the client calls `editor_overlap`, FlaxMCP-Live shall return the colliders and terrains that overlap a sphere in the editor's physics scene.
- **Rationale:** The client checks that a place is free before it puts an object there.
- **Method:** test
- **Criteria:** `EditorWorldToolsTests.OverlapAsync_ForwardsTheSphere`, `live:world_queries` (a sphere on the terrain finds it).

### SWR-1902 Query values
- **Statement:** If a query's direction is zero, its length or radius is not above 0, or a value is not finite, then FlaxMCP-Live shall fail.
- **Rationale:** Such a query has no answer. The failure names the value.
- **Method:** test
- **Criteria:** `EditorWorldToolsTests.RaycastAsync_WithAWrongValue_Throws`, `EditorWorldToolsTests.OverlapAsync_WithAWrongRadius_Throws`.

### SWR-1903 Terrain information
- **Statement:** When the client calls `editor_terrain_info`, FlaxMCP-Live shall return each loaded terrain's id, name, patches, chunk size, heightmap size, patch size and bounds.
- **Rationale:** The client finds the ground of a level before it queries heights.
- **Method:** test
- **Criteria:** `EditorWorldToolsTests.GetTerrainInfoAsync_ReturnsTheBridgeResult`, `live:world_queries`.

### SWR-1904 Terrain height
- **Statement:** When the client calls `editor_terrain_height` with x and z, FlaxMCP-Live shall return the terrain's surface height there, from the terrain's own collision.
- **Rationale:** Other colliders above the ground do not change the answer.
- **Method:** test
- **Criteria:** `EditorWorldToolsTests.GetTerrainHeightAsync_ForwardsThePoint`, `FlaxBridgeClientWorldTests.GetTerrainHeightAsync_SendsThePointAndReadsTheHeight`,
  `live:world_queries` (a flat terrain at 250 gives 250 within 1 cm).

### SWR-1905 No terrain at the point
- **Statement:** If no terrain surface lies at x and z, then FlaxMCP-Live shall fail `editor_terrain_height` with the coordinates.
- **Rationale:** A height of 0 would read as ground at sea level.
- **Method:** demonstration
- **Criteria:** `live:world_queries` (a point outside the terrain fails).

## Batch

### SWR-1950 Batch of tool calls
- **Statement:** When the client calls `batch_execute`, FlaxMCP-Live shall call the given tools in order and return each result, and stop at the first failure.
- **Rationale:** One request does a sequence of steps without a round trip for each.
- **Method:** test
- **Criteria:** `BatchToolsTests.ExecuteAsync_CallsTheToolsInOrder`, `BatchToolsTests.ExecuteAsync_StopsAtTheFirstFailure`, `live:batch`.

### SWR-1951 Batch scope
- **Statement:** FlaxMCP-Live shall let `batch_execute` call only the tools that the server registered, and not `batch_execute` itself.
- **Rationale:** A batch must not pass read-only mode, the code-execution gate or the toolset choice, and must not loop.
- **Method:** test
- **Criteria:** `BatchToolsTests.ExecuteAsync_WithAnUnknownTool_Throws`, `BatchToolsTests.ExecuteAsync_WithItself_Throws`.

## Appendix A - tools

The checker compares this table with the `[McpServerTool]` attributes in `src/FlaxMcp/Tools`. Read-only: the tool stays
in read-only mode. Code: the tool needs `FLAX_ALLOW_CODE_EXECUTION`.

| Tool | Toolset | Read-only | Code | Requirements |
| --- | --- | --- | --- | --- |
| `server_info` | server | yes | no | SWR-0012 |
| `batch_execute` | batch | no | no | SWR-1950, SWR-1951 |
| `flax_status` | server | yes | no | SWR-0016 |
| `project_info` | project | yes | no | SWR-0200 |
| `project_targets` | project | yes | no | SWR-0201, SWR-0202 |
| `project_settings` | project | yes | no | SWR-0203 |
| `content_search` | content | yes | no | SWR-0300, SWR-0301 |
| `content_asset_info` | content | yes | no | SWR-0302, SWR-0303 |
| `content_resolve_guid` | content | yes | no | SWR-0302, SWR-0303 |
| `content_material_details` | content | yes | no | SWR-0304 |
| `content_create_material` | content | no | no | SWR-0305, SWR-0306 |
| `content_create_material_instance` | content | no | no | SWR-0306, SWR-0308 |
| `content_set_material_instance_parameter` | content | no | no | SWR-0309 |
| `content_create_folder` | content | no | no | SWR-1800, SWR-1809 |
| `content_move` | content | no | no | SWR-1801, SWR-1802, SWR-1809 |
| `content_delete` | content | no | no | SWR-1803, SWR-1804, SWR-1809 |
| `content_reimport` | content | no | no | SWR-1807, SWR-1808, SWR-1809 |
| `content_create_material_transparent` | content | no | no | SWR-0306, SWR-0307, SWR-0310 |
| `scene_list` | scene | yes | no | SWR-0400 |
| `scene_outline` | scene | yes | no | SWR-0401, SWR-0402, SWR-0404 |
| `scene_find_actor` | scene | yes | no | SWR-0403, SWR-0404 |
| `build_check_scripts` | build | yes | no | SWR-0500, SWR-0501 |
| `build_compile_scripts` | build | no | no | SWR-0502, SWR-0503 |
| `build_generate_projects` | build | no | no | SWR-0503, SWR-0506 |
| `build_clear_cache` | build | no | no | SWR-0503, SWR-0506 |
| `build_game` | build | no | no | SWR-0503, SWR-0505 |
| `logs_tail` | logs | yes | no | SWR-0600, SWR-0601, SWR-0603 |
| `logs_errors` | logs | yes | no | SWR-0600, SWR-0602 |
| `logs_shader_errors` | logs | yes | no | SWR-0600, SWR-0603, SWR-0604 |
| `editor_scene_graph` | editor | yes | no | SWR-0700 |
| `editor_get_selection` | editor | yes | no | SWR-0701 |
| `editor_set_selection` | editor | no | no | SWR-0701 |
| `editor_actor_details` | editor | yes | no | SWR-0702 |
| `editor_static_model_details` | editor | yes | no | SWR-0703 |
| `editor_box_collider_details` | editor | yes | no | SWR-0703 |
| `editor_host_status` | editor | yes | no | SWR-0704 |
| `editor_create_actor` | editor | no | no | SWR-0800, SWR-0808 |
| `editor_duplicate_actor` | editor | no | no | SWR-0801, SWR-0804, SWR-0808 |
| `editor_modify_actor` | editor | no | no | SWR-0802, SWR-0808 |
| `editor_rename_actor` | editor | no | no | SWR-0803, SWR-0808 |
| `editor_reparent_actor` | editor | no | no | SWR-0803, SWR-0804, SWR-0808 |
| `editor_delete_actor` | editor | no | no | SWR-0805, SWR-0808 |
| `editor_set_static_model` | editor | no | no | SWR-0806, SWR-0808 |
| `editor_set_static_model_material` | editor | no | no | SWR-0806, SWR-0808 |
| `editor_create_box_collider` | editor | no | no | SWR-0807 |
| `editor_set_box_collider` | editor | no | no | SWR-0807, SWR-0808 |
| `editor_save` | editor | no | no | SWR-0809, SWR-0810, SWR-0811 |
| `editor_compile` | editor | no | no | SWR-0900 |
| `editor_open_scene` | editor | no | no | SWR-0901, SWR-0907 |
| `editor_create_scene` | editor | no | no | SWR-1600, SWR-1601 |
| `editor_load_scene_additive` | editor | no | no | SWR-1602, SWR-1606 |
| `editor_unload_scene` | editor | no | no | SWR-1603, SWR-1604, SWR-1606 |
| `editor_save_scene_as` | editor | no | no | SWR-1601, SWR-1605, SWR-1606 |
| `editor_set_actor_tag` | editor | no | no | SWR-1700, SWR-1701 |
| `editor_remove_script` | editor | no | no | SWR-1702 |
| `editor_create_collider` | editor | no | no | SWR-1703, SWR-1704 |
| `editor_spawn_prefab` | editor | no | no | SWR-1705 |
| `editor_create_prefab` | editor | no | no | SWR-1601, SWR-1706 |
| `editor_import_assets` | editor | no | no | SWR-1805, SWR-1809, SWR-1810 |
| `editor_import_status` | editor | yes | no | SWR-1806 |
| `editor_raycast` | editor | yes | no | SWR-1900, SWR-1902 |
| `editor_overlap` | editor | yes | no | SWR-1901, SWR-1902 |
| `editor_terrain_info` | editor | yes | no | SWR-1903 |
| `editor_terrain_height` | editor | yes | no | SWR-1904, SWR-1905 |
| `editor_play_mode` | editor | no | no | SWR-0902 |
| `editor_screenshot` | editor | no | no | SWR-0903, SWR-0904 |
| `editor_camera_screenshot` | editor | no | no | SWR-0904, SWR-0905 |
| `editor_execute_csharp` | editor | no | yes | SWR-0008, SWR-0906 |
| `editor_find_actors` | editor | yes | no | SWR-1000 |
| `editor_undo` | editor | no | no | SWR-1500, SWR-1502, SWR-1503 |
| `editor_redo` | editor | no | no | SWR-1501, SWR-1502, SWR-1503 |
| `editor_get_viewport` | editor | yes | no | SWR-1504 |
| `editor_set_viewport` | editor | no | no | SWR-1505, SWR-1506 |
| `editor_focus_actor` | editor | no | no | SWR-1507 |
| `editor_windows` | editor | yes | no | SWR-1508 |
| `editor_select_window` | editor | no | no | SWR-1509, SWR-1510 |
| `editor_frame_stats` | editor | yes | no | SWR-1400, SWR-1402, SWR-1403, SWR-1404, SWR-1405 |
| `editor_gpu_profile` | editor | yes | no | SWR-1401, SWR-1402, SWR-1403, SWR-1404, SWR-1405 |
| `editor_get_member` | editor | yes | no | SWR-1001 |
| `editor_set_member` | editor | no | no | SWR-1002 |
| `editor_invoke_method` | editor | no | yes | SWR-0008, SWR-1003 |
| `editor_add_script` | editor | no | no | SWR-1004 |
| `editor_events` | events | yes | no | SWR-1100, SWR-1101 |
| `editor_wait_for` | events | yes | no | SWR-1102 |
| `editor_job_start` | jobs | no | no | SWR-1202 |
| `job_status` | jobs | yes | no | SWR-1200 |
| `job_wait` | jobs | yes | no | SWR-1203 |
| `game_commands` | game | yes | no | SWR-1301 |
| `game_command` | game | no | no | SWR-1302 |
