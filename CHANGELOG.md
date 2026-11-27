# Changelog

[한국어](CHANGELOG.ko.md) | [English](CHANGELOG.md)

## [v1.5.1] - 2026-11-27

- Fixed Android builds failing to compile with `GooglePlayGames` not found when `SW_GOOGLEPLAY_ENABLE` is on. `SWUtils.Runtime` now references the Google Play Games plugin assembly `Google.Play.Games`.
- Added `SWCloud.SignIn` (callback) and `SignInAsync`. They open the Google Play Games sign-in screen when the player asks to sign in, such as from a sign-in button in settings. They can retry after the automatic sign-in in `Init` failed or before `Init` runs. Other platforms return the `Init` result.
- Added the `SWCloud.AuthenticationChanged` event. It reports the new state when `Init` or `SignIn` changes the sign-in state. Call `SWSaveDataManager.LoadAll` again after signing in to sync with the cloud again.
- The Google Play Games platform is activated only once (by whichever of `Init` and `SignIn` runs first).

## [v1.5.0] - 2026-11-13

- Fixed `SWSaveDataManager.LoadAll` (cloudFirst) overwriting the device save with the cloud copy without comparing them, which lost progress that had not been uploaded yet (offline play, saves after the last backup). Even in the Editor without a cloud SDK, the last backup (local fallback) overwrote the newest save.
- `LoadAll` (cloudFirst) now compares the device and the cloud. It uses the device save when the cloud is unavailable or empty, the cloud when there is no device save, and the side that changed when only one side changed since the last sync. When only the device changed, it uploads after loading. The last synced content is kept as a fingerprint in a per-slot `.json.sync` file that is never uploaded.
- When both sides changed, the account changed, or there is no sync record, it passes an `SWSaveConflict` (reason, device and cloud saves, save time, save count) to `SWSaveDataManager.ConflictHandler`. The game calls `UseCloud` or `KeepLocal`. Without a handler, nothing is overwritten and the device save is used.
- Save files and cloud backups are encrypted with AES (`SWSaveDataManager.EncryptFiles`, on by default). The key comes from the same settings as `SWPlayerPrefs` and a new IV is generated on every write. Plain files and cloud data from earlier versions are still read. Files saved by this version cannot be read by earlier versions.
- `SWCloud`: Google Play Games conflict resolution now uses the most recent save (`UseMostRecentlySaved`) instead of the play time that was never recorded (`UseLongestPlaytime`). Added the signed-in account ID (`AccountId`). Turning on `SimulateCloudInEditor` uses a separate file as the cloud in the Editor so the compare and conflict flow can be checked.
- `SWPlayerPrefs.ExportSlotToJson` sorts entries by key, so equal values produce equal JSON.
- `RestoreFromCloud` still applies the cloud without comparing (for a restore the user chose). Device-only calls (`LoadAll(cloudFirst: false)`, `SaveAll(backupToCloud: false)`) behave the same.

## [v1.4.9] - 2026-10-30

- Fixed `SWVibration` not vibrating because Android builds lacked the `android.permission.VIBRATE` permission. `SWVibration` calls the native `Vibrator` on Android, so Unity does not add the permission automatically; the package now declares it in `Runtime/Plugins/Android/SWVibration.androidlib`.
- `SWVibration` now resolves the Android `Vibrator` once and reuses it, removing the repeated service lookups on each vibration and the undisposed `AndroidJavaObject` instances.

## [v1.4.8] - 2026-10-20

- Added per-sound volume (0-1) to `SWAudioLibrary` entries. It multiplies with master, music, and effect volumes, and the default of 1 preserves existing loudness.
- Added an Apply Volume to Playing button to the `SWAudioLibrary` inspector so changed volumes apply immediately to music and effects that are already playing.
- `SWAudioManager` now interpolates a fade ratio instead of the raw volume for music fades, so master and per-sound volume changes also apply during a fade.

## [v1.4.7] - 2026-10-13

- Cached the `SWPlayerPrefs` AES key and IV after the first PBKDF2 derivation to avoid repeating the 1,000-iteration calculation on reads and writes. Preserved existing encryption parameters and the stored data format.
- Cleared encryption settings and derived values in `ReloadSettings` and at play startup, including when domain reload is disabled.

## [v1.4.6] - 2026-10-05

- Added a Use Text Color option to `SWToggleExtension`. Turning it off allows standard Toggle behavior without a label reference, hides the related settings and missing-reference warning, and immediately skips color updates. It defaults to enabled to preserve existing behavior.

## [v1.4.5] - 2026-10-05

- Added `SWToggleExtension` with selected/unselected TextMeshPro colors, standard ToggleGroup behavior, and editor previews.
- Applied the shared Iris Line theme and settings panels to both extension inspectors. UI Toolkit elements and serialized properties are prepared when the inspector is created.
- Subscribed to toggle changes once per lifetime, blocked button holds during cooldowns, and stopped repetition after interaction is disabled. Prepared repeat timing once per hold and clamped invalid timing values.
- Connected component icons, component dots, missing-script warnings, and active toggles to the right side of Unity 6.6's new Hierarchy. Recycled rows release previous object callbacks, and active-toggle hit areas account for missing-script warnings.

## [v1.4.4] - 2026-09-22
- Unity 6.6 fix

## [v1.4.3] - 2026-09-20

- Updated the shared theme across the data workspace, editor windows and graphs with gray-purple colors, consistent text and control sizing, and clearer selection, active tab and creation button states. Moved the shared stylesheet to `Editor/StyleSheet/SWEditorThemeStylesheet.uss`, preserving its asset identifier.
- Applied a dedicated theme with separate colors and sizing to `SWMonoBehaviour` and `SWScriptableObject` in the standard Inspector. Embedded inspectors follow the editor window theme, while explicitly assigned group colors and graph execution state colors are preserved.
- Added UI Toolkit fields for read-only, dropdown, Boolean condition and enum condition attributes. Dropdown values and condition changes are tracked, with existing IMGUI paths retained.
- Preserved content width in narrow windows, wrapped tabs across rows and reduced clipping of long titles, descriptions and help messages. Added scrolling to the input debugger and TextMeshPro manager, and improved navigation selection and window title restoration after script reloads.
- Updated the input debugger to read mouse, keyboard and touch state through the project's Input System or legacy Input Manager configuration. Missing input packages or devices return default values.
- Cleared random simulator results when entry names or weights change, and made acquisition statistics display the target, session count and pity settings captured when the simulation ran.

## [v1.4.2] - 2026-09-18

- Limited SWUtils Data Editor searches to multiple user-selected folders and their descendants. SWUtils's `Samples/Data` is the default. Initial setup and Settings support adding, editing, removing and excluding folders. Empty or missing folders never fall back to a whole-project search.
- Removed asset preloading from type setup and applied enabled types before loading search results. Editor window and inspector types are excluded from data asset discovery.
- Spread asset loading across editor updates and added progress, cancellation and retry controls. Cancellation and loading failures preserve the previous list and open asset state.
- Grid and list views create only visible rows. Workspace and shared theme stylesheets are resolved directly, and native asset creation monitoring is limited to the destination folder to reduce whole-project searches.
- Removed `Temp`, `Tests` and test metadata from the package. Kept samples, documentation and the functional `SWRectDummy` and Test Tools Window utilities.
- Documented search folder setup and upgrade steps in both READMEs. Existing project data appears after its folders are added to the search scope.

## [v1.4.1] - 2026-09-14

- Scoped the shared theme to editor windows and embedded editing panels. Unity's standard Inspector window retains the existing SWUtils style.

## [v1.4.0] - 2026-09-14

- Added SWUtils Data Editor with asset browsing, categories, favourites, inspector tabs, locking, type configuration, creation workflows and extension registration.
- Applied a shared theme to the 23 existing editor windows and inspectors. Refined sidebar navigation, text contrast, input fields and attribute group spacing while preserving explicitly assigned group colors.
- Removed repeated accent colors from ordinary headings and nested borders from validation messages, and replaced category placeholder characters with folder icons.
- Made saved settings the source for categories. Added the eight defaults once, preserving later edits and deletions.
- Prioritized SWSamples for sample folders, including Git package installations and imported samples, while excluding similarly named packages and folders.
- Preserved search, foldouts and scroll positions in type setup and creation/filter lists. Added Back to settings and Done with automatic saving.
- Grouped creation options by SWUtils or other assets, then by searchable, collapsible categories. SWUtils samples without namespaces are identified by their assembly.
- Grouped filters by source, category and type, added group selection, and removed disabled types from saved filters.
- Fixed scrollbar input-style interference, icon centering, narrow inspector clipping and the Cell size input. Small cards accommodate names, icons and badges without overlap.
- Added sixteen workspace tests covering classification, search, identity, extensions, duplication, inspector locking and view restoration, plus a guide with category setup instructions and public reference analysis.

## [v1.3.1] - 2026-09-13

- Validate save input before applying it and restore preferences on failure. Replace files after temporary writes, check backups when loading fails, and restore asynchronous responses to the requested slot.
- Complete quests after all rewards succeed, persist granted reward records for retries, and isolate notification exceptions from completion.
- Queue nested state transitions in request order. Allow scene cancellation only before the engine operation starts, and clean up request state around failures and callbacks.
- Fixed shared realtime waits, popup redisplay, pool activation order and volume updates for playing sound effects.
- Validate required table columns, boolean values and quoted localization fields. Fixed subtree cycles, blackboard updates, timers, event diagnostics, submit input, stat range notifications and conditional-field caching.
- Use TextMeshPro from Unity UI 2.0 and declare required engine modules. Enable iCloud integration only with a native bridge and `SW_ICLOUD_ENABLE`.
- Organized all feature descriptions, usage examples, editor menus and navigation in the README, condensed release notes and duplicate comments, and added `SetGaugeText` while retaining `SetGauge`.

## [v1.3.0] - 2026-09-10

- Added skill tree authoring, runtime and views, with prerequisites, repeat upgrades, multiple currencies, refunds, persistence and resets that retain permanent nodes.
- Added the MiningSkillTree example with 81 nodes across 6 paths, saved layouts, dragging, zooming and node navigation.
- Views use the project font and node size configured on TreeView. Example generation and layout tools run from the inspector.
- Grouped shared `SWIdentifiedObject` fields into a collapsed base-definition section that remembers its expanded state.

## [v1.2.2] - 2026-09-07

- Updated object identifiers and hierarchy handling for Unity 6.4+, and graph dropdowns and object searches for Unity 6.6.
- Validated Runtime, Editor and Samples compilation against Unity 6000.6.0f1 and 6000.3.11f1 reference assemblies for this release.

## [v1.2.1] - 2026-09-07

- Standardized Korean code regions and documentation comments, removed repeated explanations and clarified `SWTimer.Reset`. Runtime behavior was unchanged.

## [v1.2.0] - 2026-09-07

- Added the experimental quest and achievement module, editor, separate databases, progress reports, extensible conditions and rewards, and replaceable save stores.
- Fixed negative progress, restored groups and tasks by code name after reordering, and prevented completed rewards from being granted again on restore.

## [v1.1.1] - 2026-08-27

- Reorganized Korean and English documentation and screenshots, and declared Physics and Physics 2D dependencies.
- Fixed editor references in player builds and platform-specific vibration branches.

## [v1.1.0] - 2026-07-22

- Added layered and stack state machines, graph assets, factories, editors and runtime inspection.
- Added behaviour trees, blackboards, subtrees, custom nodes and runners.
- Added graph lists, automatic layout, node search and categories, script templates and saved editor settings.
- Raised the minimum version to Unity 6 and fixed graph selection, type lookup and transition summary positioning.

## [v1.0.16] - 2026-07-10

- Added identified-asset icons and Stat System Editor list sizing, sorting and display settings; reorganized related menus.

## [v1.0.15] - 2026-07-08

- Added debug console keys, modifiers, touch input, optional Input System support and performance overlay settings.

## [v1.0.14] - 2026-07-07

- Improved conditional fields, subclass selection and base-class inspector groups.

## [v1.0.13] - 2026-07-07

- Updated package metadata and installation URLs.

## [v1.0.12] - 2026-07-07

- Renamed namespaces to avoid Unity and .NET type collisions: `SW.Attributes`, `SW.Coroutines`, `SW.Debugging`, `SW.ScreenResolution` and `SW.EditorTools.Attributes`.

## [v1.0.11] - 2026-07-06

- Reorganized namespaces under `SW.*` and renamed public `SWUtils...` types to `SW...`, preserving existing save keys.
- Updated Korean XML comments, attribute examples and Korean and English documentation.

## [v1.0.10] - 2026-07-02

- Fixed read-only package installation by matching folder and metadata filenames.

## [v1.0.9] - 2026-07-02

- Added `SWScriptableObject`, editing of native PlayerPrefs, `long` and `double` persistence, and `SWTime.ToDateTime`.
- Added event log controls, class-field table import and vertical tables. Renamed `SWUtilsRefillTimer` to `SWRefillTimer`, preserving save keys.

## [v1.0.8] - 2026-06-16

- Added large-number formatting and its preset editor, plus `SWRectDummy` for raycast areas without a mesh.

## [v1.0.7] - 2026-06-08

- Added event publish and subscription diagnostics, and pool creation, activity and return monitoring.
- Split menus into `SWTools/Debug` and `SWTools/Utils` and fixed Steam branch compilation in the editor.

## [v1.0.6] - 2026-06-02

- Added `SWSubClassSelector`, `SWAddTypeMenu`, `SWHideInTypeMenu` and examples of implementation type selection in lists and arrays.

## [v1.0.5] - 2026-05-29

- Added the TextMeshPro font manager performance tab and checks for atlases, glyphs, fallback fonts and materials.

## [1.0.0] - 2026-03-19

- Initial release of runtime utilities and editor tools.
