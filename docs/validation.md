# Validation

## Offline checks

The build uses the installed Oxygen Not Included 766087 assemblies, with compiler warnings treated as errors. The portable ZIP contains the independent mod DLL, two game manifests and installation instructions. The build reopens the ZIP and validates each file against the staging directory.

- `tests/input/Run.ps1` exercises input ownership, combined two-finger pan and pinch, single-action taps, hold and release, tool cancellation, focus loss, reconnect cancellation, an extra finger, promoted mouse filtering and Win64 contact ABI sizes.
- `tests/windows/Run.ps1` uses offscreen Win32 windows to verify native attach, duplicate-window guard, restoration of existing window registration, replacement attach and cleanup on window destruction.
- `tests/test-preferences.ps1` verifies fresh settings, immediate persisted edits, allowed ranges, atomic replacement and malformed-file recovery in an isolated path.
- `tests/verify-moono-apis.ps1` resolves the compiled Unity and TextMeshPro metadata references against installed Moono assemblies and UI packages. The game layer’s camera, research and cluster map reflection fields were also checked against build 766087.

## Live acceptance

Use the same sequence on a native touchscreen and a remote source that sends Windows contacts. Check a single selection, a list swipe with no changed button, a two-finger pan and pinch while one anchor stays over a tile, and a long press on overlapping objects. Check rotation, priorities and overlays through the toolbar. On the research and cluster maps, pinch and drag the canvas, then use a normal button.

While holding a dig or build preview, add a second finger, switch focus, and exercise an interrupted remote session. Each canceled gesture should leave the task queue unchanged. Compare with a normal release that submits the previewed stroke. Also check mouse handoff, window resizes and a scaled desktop.

For the floating controls, tap the settings launcher, change its size with both adjustment buttons, and close settings. Drag the launcher across the map by touch and mouse. Check that the gesture moves the controls without opening settings, panning the map, or committing an active tool. Drag to each viewport edge, reopen settings, restart the game to verify the position and size, and reset placement with both left- and right-handed layouts.

The recorded offline build and fixture results do not establish hardware or remote-session acceptance.
