# Validation

## Offline checks

The build uses the installed Oxygen Not Included 766087 assemblies, with compiler warnings treated as errors. The portable ZIP contains the independent mod DLL, two game manifests and installation instructions. The build reopens the ZIP and validates each file against the staging directory.

- `tests/input/Run.ps1` exercises input ownership, combined two-finger pan and pinch, single-action taps, hold and release, tool cancellation, focus loss, reconnect cancellation, an extra finger, promoted mouse filtering and Win64 contact ABI sizes.
- `tests/windows/Run.ps1` uses offscreen Win32 windows to verify native attach, duplicate-window guard, restoration of existing window registration, replacement attach and cleanup on window destruction.
- `tests/test-preferences.ps1` verifies fresh settings, immediate persisted edits, allowed ranges, atomic replacement and malformed-file recovery in an isolated path.
- `tests/verify-moono-apis.ps1` resolves the compiled Unity and TextMeshPro metadata references against installed Moono assemblies and UI packages. The game layer’s camera, research and cluster map reflection fields were also checked against build 766087.
- `tests/verify-touch-construction.ps1` checks the compiled staging, confirmation and exit paths against the stock construction tool APIs.

## Live acceptance

Use the same sequence on a native touchscreen and a remote source that sends Windows contacts. Check a single selection, a list swipe with no changed button, a two-finger pan and pinch while one anchor stays over a tile, and a long press on overlapping objects. Check rotation, priorities and overlays through the toolbar. On the research and cluster maps, pinch and drag the canvas, then use a normal button.

While holding a dig or build preview, add a second finger, switch focus, and exercise an interrupted remote session. Each canceled gesture should leave the task queue unchanged. A dig stroke submits on release. A building preview remains after release and submits once through the dedicated Place button. Check single buildings, rotate before placing, a dragged utility line with a bend, and Exit Build while the main touch toolbar is collapsed. Also check mouse handoff, window resizes and a scaled desktop.

For the floating controls, open and close the toolbar and verify the launcher stays put. Open settings from the expanded panel, change the dock size with both adjustment buttons, and close settings. Drag the launcher across the map by touch and mouse. Check that the gesture moves the controls without toggling the toolbar, panning the map, or committing an active tool. Drag to each viewport edge, reopen settings, restart the game to verify the position and size, and reset placement with both left- and right-handed layouts. Check that closing the toolbar closes its shortcuts and restores normal hit-testing to the covered area.

For mouse and touch handoff, leave the mouse on object A and tap a distinct object B with touch. Check that the first tap selects B. Click A with the mouse again, then touch B while its cell differs from the mouse cursor cell. Repeat with an active construction tool and verify the submitted location matches its preview. Check that the precision-aim indicator stays in sync between the toolbar and settings and reflects the saved value after reopening the game.

If the handoff still fails, turn on input diagnostics before repeating the A/B sequence. Record whether the latest contact changes, its position, the displayed mouse position sampled before touch dispatch, and which object is selected. Then try a UI button in a different position. The result distinguishes contact receipt from an incorrect hit or a later mouse event.

To separate a retained selection from a new selection at the mouse cursor, click object A with the mouse, move the mouse to C without clicking, then touch B. The diagnostic build shows the contact, gesture route, world hit and immediate selection, current selection, and latest forwarded left-button press. The left-button location uses window client coordinates and its time is shown relative to the touch sample. A remaining selection of A requires a different investigation from a newly selected C.

Repeat with clearly different objects and with space containing a gas or liquid. For a selected cell proxy, check that its actual object cell matches the touched world cell. Check that the selected cell remains in the details panel after moving the mouse and that a second tap on the same cell works. Include a solid building, overlapping targets reached by long press, and an overlay with different cell eligibility.

With Better Info Cards enabled, leave the mouse over A and tap B. Check the hover card for the world data at B and for placement near B, then move the mouse to C without clicking and check that the card moves to C. The selected object or cell should remain at B until a new explicit selection. Repeat with the mouse over ordinary UI chrome, a pane that blocks world interaction, and touch panning. Check both stock and Better Info Cards renderers when available.

The recorded offline build and fixture results do not establish hardware or remote-session acceptance.

## HUD performance comparison

Use the same Moono build, colony, simulation speed, viewport and rendering settings. Compare the disabled mod and both mod versions during idle and mouse play. Compare the two mod versions for the same touch actions, including opening settings, moving the launcher and dragging a construction preview. Record median and 95th-percentile frame times, simulation throughput, and managed allocations for each run. Include a collapsed-toolbar run so the usual play state is measured.
