# Stream Tracer: Documentation

Version 0.1.3 · Rhino 8 · Grasshopper 1

This guide describes the checked-in source. Package availability and runtime compatibility must be verified separately; the test checklist below is not a record of passed tests.

This document covers how to install and use Stream Tracer, how it works inside, and how to change, test and release it. For a quick overview, see the [README](../README.md).

**Contents**

1. [Overview](#1-overview)
2. [Installation](#2-installation)
3. [User guide](#3-user-guide)
4. [Everyday workflows](#4-everyday-workflows)
5. [How it works](#5-how-it-works)
6. [Code reference](#6-code-reference)
7. [Customising](#7-customising)
8. [Testing](#8-testing)
9. [Building and releasing](#9-building-and-releasing)
10. [Troubleshooting](#10-troubleshooting)
11. [Known limitations](#11-known-limitations)
12. [Roadmap](#12-roadmap)
13. [Changelog](#13-changelog)

---

## 1. Overview

Large Grasshopper definitions quickly become hard to read. Wires cross, some are hidden, and finding out what a slider affects, or where a piece of data comes from, means following wires by hand across the canvas.

Stream Tracer does that for you. When you select a component, it:

- finds everything **upstream**: all the components whose data flows into the selection
- finds everything **downstream**: all the components that use the selection's output
- redraws those chains in colour and fades everything else

It runs as a canvas add-on rather than a component. It loads when Grasshopper starts and works on any definition you open.

Stream Tracer never changes your data, wires or results. The only keys that change anything are the arrange keys (`F12`, `Shift+F12`, `Ctrl+F12` / `Option+F12`): they move boxes on the canvas, always as one undo step, and Grasshopper then marks the file as modified.

---

## 2. Installation

### Requirements

- Rhino 8 (Windows or Mac)
- Grasshopper 1, the version included with Rhino 8

### From the Package Manager (recommended)

1. In Rhino, type `_PackageManager`.
2. Search for **StreamTracer** and click **Install**.
3. Restart Rhino and open Grasshopper.

To **update**, open `_PackageManager`, find StreamTracer and install the newest version, then restart Rhino.
To **uninstall**, click **Uninstall** on StreamTracer in `_PackageManager`, then restart Rhino.

### Manual install (your own build)

1. Build the plugin (see [section 9](#9-building-and-releasing)) or take `StreamTracer.gha` from a release.
2. In Grasshopper, go to *File → Special Folders → Components Folder*.
3. Close Rhino, then copy `StreamTracer.gha` into that folder.
4. On Windows, right-click the file, choose *Properties*, and tick **Unblock** if it appears.
5. Start Rhino and open Grasshopper.

> Don't install both the Package Manager version and a manual copy. Grasshopper would load two copies and every action would happen twice.

### Check it's working

Open any definition and click a component. If the rest of the canvas fades and wires light up, Stream Tracer is running. Press `F8` and an "STREAM TRACER ON/OFF" badge should appear in the bottom-right corner.

---

## 3. User guide

### 3.1 Tracing a component

Click any component. Stream Tracer immediately shows:

| What you see | Meaning |
| --- | --- |
| Lime glow around the component | Your selection |
| Blue wires and outlines | **Upstream**: everything that feeds into the selection, directly or indirectly |
| Purple wires and outlines | **Downstream**: everything that uses the selection's output, directly or indirectly |
| Faded components, groups and wires | Not connected to the selection |
| Dark counter badge under the selection | How many components are upstream and downstream, for example `12 UP │ 5 DOWN` |

Click empty canvas to clear the trace.

**What can be traced:** any component (clusters count as one component) and any standalone parameter, such as number sliders, panels, curve or point parameters, and toggles. Groups, scribbles and other non-data objects are ignored when selected.

**Multiple selections:** select several components (Shift-click or drag a window) and Stream Tracer traces all of them together. The chains are combined, so you see everything that feeds into, or comes out of, any of them. The counter badge appears under the first selected component.

**Wires you normally can't see:** wires set to *hidden* or *faint* display are redrawn in colour when they're part of the chain, so the trace shows the real connections, not just the visible ones.

### 3.2 Keyboard shortcuts

Click the canvas first so it has keyboard focus. On a Mac you may need to hold `fn` with the F-key.

| Key | Action | Feedback |
| --- | --- | --- |
| `F8` | Turn the tracer on or off | Badge in the bottom-right corner for 2 seconds |
| `F6` | Cycle direction: **Both → Upstream only → Downstream only** | Message in Rhino's command line |
| `F7` | Cycle depth limit: **All → 1 → 2 → 3** | Message in Rhino's command line |
| `F9` | Select every object in the current chain (use it to drag an arranged chain) | Command line: `Stream Tracer selected N objects` |
| `F10` | Zoom the canvas so the whole chain fits on screen | Smooth 0.3-second zoom |
| `F12` | Arrange the selected component and its direct neighbours (one step in the active F6 direction) into a left-to-right flow | Command line: `... direct neighbours (F12)`. One undo step |
| `Shift+F12` | Arrange the whole chain (follows F6 direction and F7 depth) | Command line: `... whole chain, depth All (Shift+F12)`. One undo step |
| `Ctrl+F12` or `Option+F12` | Arrange only the selected objects | Command line: `... your selection (Ctrl+F12)`. One undo step |

### 3.3 Depth limit (F7)

By default (**All**) the trace follows the chain to its very ends. On a large definition that can light up most of the canvas. The depth limit keeps the trace close to your selection:

- **1**: only components wired directly to the selection
- **2**: those, plus the components wired to *them*
- **3**: one step further

Depth is counted separately in each direction, and each component is placed at its **shortest** distance from the selection.

### 3.4 Direction (F6)

- **Both** (default): blue and purple
- **Upstream only**: "where does this come from?" Useful for finding the source of a wrong value.
- **Downstream only**: "what does this affect?" Useful before you change or delete something.

The depth and direction settings also apply to **F9**, **F10** and **Shift+F12**. F12 uses depth 1 regardless of F7, but respects F6. Ctrl/Option+F12 ignores both settings.

### 3.5 Select chain (F9)

F9 selects everything in the current chain (the selection, plus upstream and downstream within the current depth and direction) and deselects everything else. Use it to move, copy, group, disable or cluster a whole chain at once.

> After F9, the *whole chain* is your selection, so the trace now starts from all of those components and usually grows. To return to the original trace, click the original component again.

### 3.6 Zoom to chain (F10)

F10 fits the whole chain on screen, with some margin around it. Combined with the depth limit, it's a fast way to jump to a component's immediate neighbours in a big definition.

> On Windows, F10 is also the standard key for activating a window's menu bar. If the Grasshopper menu becomes highlighted instead of zooming, click the canvas and press F10 again.

### 3.6b Arrange chain (F12, Shift+F12, Ctrl+F12)

Three keys tidy components into a clean left-to-right flow:

- **Columns:** each box goes in the column after the last thing that feeds it, so inputs (sliders, panels...) are on the far left and results on the right.
- **Straight wires:** each box sits at the height of what feeds it; boxes with no inputs line up with what they feed. The layout spaces boxes within columns and attempts to reduce crossings; it does not guarantee a crossing-free layout.
- **By parts:** groups of objects that aren't wired to each other get their own band, stacked top to bottom with empty space between them.
- **Grid:** positions snap to a 10 px grid.

The original traced component/parameter selection is retained, so you can press another arrange key straight away and it starts from the same component. To drag the arranged chain somewhere else, press `F9` to select it. The command line says which key ran, e.g. `arranged 7 objects: direct neighbours (F12)`.

- **F12: selection + direct neighbours.** The first traced selected component acts as the anchor unless collision avoidance shifts the block. Only it and the components wired *directly* to it are arranged: one step upstream on the left, one step downstream on the right. This ignores the F7 depth setting, so it never grabs half the file.
- **Shift+F12: the whole chain.** Same as F12 but follows the chain as far as the F7 depth allows (**All** by default, so everything before and after). In a messy file where everything is connected, this can be almost the whole definition.
- **Ctrl+F12 (or Option+F12): only the selection.** No tracing. Select just the objects you want to tidy (drag a window around them, or Shift-click) and press Ctrl+F12. Only those move, starting where the selection already is. Wires to objects outside the selection are ignored. Handy to tidy a messy file part by part.

F6 direction applies to F12 and Shift+F12: with *Upstream only* just what comes before is arranged, and nothing downstream moves.

> These are the only keys that move things on the canvas. Each press is one undo step, so `Ctrl+Z` puts everything back. If the new layout would land on top of components that aren't being arranged, the whole block (the selected component included) is moved to a free spot found by searching down and up, then right, with a fallback below the other active objects. The zoom never changes; the view only slides if the block ends up off screen; the command line then says *moved to a free spot*. On a Mac you may need `fn` with the F-key, and macOS may use Ctrl+F12 for its own shortcuts (System Settings › Keyboard › Keyboard Shortcuts).

**Grouping and restoring:** the arrange commands do not create Grasshopper groups or store a persistent original layout. To group manually, select the desired objects (or use F9 with matching direction/depth), then use Grasshopper’s native grouping command. Use Ctrl+Z immediately after arranging to restore the previous pivots; later edits must be undone first. F11 is not assigned by Stream Tracer.

### 3.7 Turning it off (F8)

F8 turns the highlight off without uninstalling anything, which is handy when you want the normal Grasshopper selection display. Press F8 again to turn it back on.

> Settings aren't saved. Each time Rhino starts, the tracer is **on**, direction is **Both** and depth is **All**.

---

## 4. Everyday workflows

**Debugging a wrong result.** Select the component showing the wrong value and press `F6` until you see *Upstream only*. Every component that could be responsible is now highlighted, and nothing else is.

**Checking before you change something.** Select a slider or component and press `F6` for *Downstream only*. The counter tells you how much of the script depends on it.

**Finding unused parts.** Select your final output components. Anything that stays faded doesn't contribute to those outputs.

**Reorganising a messy script.** Select a component, arrange its neighbours with `F12` or its traced chain with `Shift+F12`. Use `F9` with matching trace settings to select the desired chain, then group or drag it manually. Use undo to reverse layout edits.

**Navigating a big file.** Select a component, set depth to `1` or `2` with `F7`, and press `F10` to zoom to its direct neighbourhood.

**Teaching and presenting.** Click through a definition component by component to show students how data flows from inputs to outputs.

---

## 5. How it works

### 5.1 Architecture

```
Grasshopper starts
   │
   ▼
StreamTracerLoader (GH_AssemblyPriority)
   │  waits for the canvas, then:
   ├── TraceRenderer.Attach(canvas)   paint hooks + F8
   └── canvas.KeyDown                 F6, F7, F9, F10, F12 (+Shift / Ctrl)
                                          │
                                          ▼
Every canvas repaint ──► TraceRenderer ──► TraceEngine.Trace(document)
                              │                 │  (cached result if nothing changed)
                              │                 ▼
                              │            TraceResult
                              │   Selected / Upstream / Downstream / Wires / depths
                              ▼
               draws fade, coloured wires, outlines, counter, badge

F9 / F10 ──► ChainActions ──► TraceEngine.Trace(document) ──► select / zoom
F12 (+Shift / Ctrl) ──► ChainLayout ──► columns ──► free-spot check ──► one undo record ──► move boxes
```

`TraceResult` is the only shared structure. The engine fills it, and the renderer and actions only read it.

### 5.2 Loading

`StreamTracerLoader` is a `GH_AssemblyPriority`, so Grasshopper runs it once at start-up, before any component is placed. It subscribes to `Instances.CanvasCreated` (or uses the existing canvas if one is already open) and hooks the renderer and keyboard handlers onto it exactly once.

### 5.3 Finding the chain (TraceEngine)

1. **Starting points.** Read the document's selected objects and keep the components and standalone parameters.
2. **Graph walk.** A breadth-first search runs in each requested direction:
   - **upstream:** for each input parameter, follow `Sources` back to the parameter that sent the data
   - **downstream:** for each output parameter, follow `Recipients` forward
   - for every link found, the object that *owns* the parameter on the other end (`Attributes.GetTopLevel.DocObject`) becomes the next node, so a wire into a component's third input leads to that component
3. **Level by level.** The search processes one level at a time, so each node is recorded at its shortest distance (`UpstreamDepth` / `DownstreamDepth`), and the depth limit stops the walk after N levels.
4. **Loops are safe.** A visited set ensures each node is processed once, so circular definitions (for example Anemone loops or Data Input/Output round-trips) can't make it run forever.
5. **Wires.** Every link walked is stored as a `Wire` (from-parameter, to-parameter, direction, depth) so the renderer can redraw it.

### 5.4 Caching

The canvas repaints many times per second while you pan or zoom, but the chain only changes when something meaningful changes. `TraceEngine` keeps the last `TraceResult` and reuses it unless one of these has changed:

- the selection (compared as an ordered list of IDs)
- the depth limit or direction
- the document: a change counter is raised on the document's `UndoStateChanged`, `ObjectsAdded` and `ObjectsDeleted` events, which cover wiring, unwiring, adding, deleting, moving, undo and redo

`TraceEngine.Invalidate()` forces a recompute if you ever need it.

### 5.5 Drawing (TraceRenderer)

Grasshopper paints in this order: background → groups → wires → objects. Stream Tracer adds two steps:

1. **After wires** (`CanvasPostPaintWires`): get the trace, cover the visible canvas with a semi-transparent layer in the canvas background colour (which fades groups and all wires), then redraw each chain wire on top in blue or purple using Grasshopper's own wire shape (`GH_Painter.ConnectionPath`).
2. **After objects** (`CanvasPostPaintObjects`): for every object, draw a lime glow around selected ones, a rounded blue or purple outline around chain members, or a fade rectangle over everything else. Then draw the counter badge.

The **counter** and the **on/off badge** are drawn in screen pixels rather than canvas units, so they stay the same readable size at any zoom level. The counter sits below the selection, moves above it if there's no room, and is skipped entirely if it would be clipped or cover the component.

On **dark canvases** (background brightness below 40%), upstream wires and outlines get an extra light-grey edge so the dark blue stays visible.

### 5.6 Failure safety

A plugin that throws during painting can break the whole canvas, so:

- the trace is wrapped in `try/catch`, and if an object misbehaves, whatever was found so far is drawn
- each drawing step (wires, objects, counter, badge) runs inside `Safe(...)`. If a step throws once, for example because a drawing feature is missing on Rhino for Mac, that step is turned off for the rest of the session and a message is printed to Rhino's command line. The rest of Stream Tracer keeps working.
- every key press runs inside `try/catch`. If a key fails, Rhino's command line says `Stream Tracer something went wrong (...)` and nothing else happens. If an arrange fails halfway, the undo record is already saved, so `Ctrl+Z` puts every box back.

### 5.7 Security and privacy

- **No network.** The plugin contains no network code: it sends nothing and downloads nothing. There is no telemetry or usage tracking.
- **No files.** It doesn't read or write files, settings or the registry. The only resource it loads is its own icon, embedded inside the `.gha`.
- **Doesn't change your data.** Tracing only reads the wiring and draws on top of the canvas. The arrange keys (`F12`, `Shift+F12`, `Ctrl+F12` / `Option+F12`) only move boxes, as one undo step; values, wires and geometry are never touched.
- **Same permissions as Rhino.** Like every Grasshopper plugin, a `.gha` runs inside Rhino with Rhino's permissions, so only install plugins from sources you trust. The `.gha` isn't code-signed (Grasshopper doesn't require it, and almost no plugins are).
- **Open source.** All the code is in this repository, so anyone can check what it does.
- **Official distribution.** Releases are published only through the official Rhino Package Manager (`yak.rhino3d.com`), where only the package owners' Rhino accounts can publish new versions. Owners can be listed with `yak owner list StreamTracer`.

---

## 6. Code reference

### TraceEngine.cs

| Member | Description |
| --- | --- |
| `Trace(GH_Document doc)` | Traces the current selection with the current `MaxDepth` and `Direction`. Uses the cache. |
| `Trace(doc, maxDepth, direction)` | Same, with explicit settings. `maxDepth` 0 = no limit. |
| `MaxDepth` | Current depth limit (0 = All). Changed by `CycleDepth()`. |
| `DepthSteps` | Values `F7` cycles through: `{ 0, 1, 2, 3 }`. |
| `Direction` | Current `TraceDirection`. Changed by `CycleDirection()`. |
| `CycleDepth()` / `CycleDirection()` | Move to the next setting and return it. |
| `DepthLabel()` / `DirectionLabel()` | Human-readable text for messages. |
| `Invalidate()` | Discard the cached result. |

`TraceResult` fields: `Selected`, `Upstream`, `Downstream` (sets of instance IDs), `UpstreamDepth`, `DownstreamDepth` (ID → steps from selection), `Wires` (list of `Wire`), `MaxDepth`, `Direction`, `IsEmpty`.

`Wire` fields: `From`, `To` (`IGH_Param`), `IsUpstream`, `Depth`.

### TraceRenderer.cs

| Member | Description |
| --- | --- |
| `Attach(GH_Canvas)` | Hooks the paint events, the badge timer and the `F8` key. |
| `Enabled` | Whether the tracer draws anything. Toggled by `F8`. |
| `OnPostPaintWires` | Computes the trace, fades the canvas, draws chain wires. |
| `OnPostPaintObjects` | Fades or outlines each object and draws the counter. |
| `DrawCounter` | Screen-space `N UP │ N DOWN` badge. |
| `DrawToggleNotice` | Screen-space on/off badge, shown for 2 seconds after `F8`. |

### ChainActions.cs

| Member | Description |
| --- | --- |
| `SelectChain(GH_Canvas)` | Selects every object in the current chain and deselects the rest. Returns the count. |
| `ZoomToChain(GH_Canvas)` | Animates the view to the chain's bounding box plus padding. Returns `false` if there's nothing to zoom to. |

### ChainLayout.cs

| Member | Description |
| --- | --- |
| `ArrangeChain(GH_Canvas, int maxDepth)` | Arranges the traced chain. `F12` passes `1` (direct neighbours), `Shift+F12` passes the current F7 depth. The selection is kept. |
| `ArrangeSelection(GH_Canvas)` | Arranges only the selected components and params (`Ctrl+F12` / `Option+F12`). |
| `LastShifted` | `true` if the last arrange moved the block to a free spot. |

Layout steps: split into parts (islands of wired-together objects) → columns by longest chain of inputs → order columns to reduce crossings → heights follow the inputs → snap to a 10 px grid → keep the selected component in place → if anything would overlap other components, move the whole block to the nearest free spot → one `GH_UndoRecord` of `GH_PivotAction`s → move the boxes. Spacing constants `GapX`, `GapY`, `GapPart` and `Grid` are at the top of the file.

### StreamTracerLoader.cs

Start-up hook (`GH_AssemblyPriority`). Attaches the renderer and handles `F6`, `F7`, `F9`, `F10` and `F12` (with Shift / Ctrl / Option), writing feedback to Rhino's command line. The loader’s keyboard switch is wrapped in `try/catch`; F8 is handled separately by the renderer.

### StreamTracerInfo.cs

Plugin metadata shown by Grasshopper: name, version, description, author, contact, ID and the 24 px icon, which is embedded in the `.gha` from `Resources/StreamTracer_24.png`.

> Never change the `Id` GUID. Grasshopper uses it to recognise the plugin across versions.

---

## 7. Customising

All visual settings are constants at the top of `TraceRenderer.cs`:

| Setting | Current value | Effect |
| --- | --- | --- |
| `UpColor` | `(0, 91, 120)` dark blue | Upstream wires and outlines |
| `DownColor` | `(66, 22, 94)` dark purple | Downstream wires and outlines |
| `SelectedColor` / `GlowColor` | `(198, 255, 52)` lime | Selection outline and glow |
| `FadeAlpha` | `179` | Fade strength: 0 = none, 255 = unrelated objects disappear |
| `WireWidth` | `5` | Thickness of chain wires |
| `OutlineWidth` | `2.5` | Thickness of chain outlines |
| `CornerRadius` | `5` | Roundness of outlines |
| `CounterFontSize` / `CounterHeight` | `12` / `30` | Counter badge size, in screen pixels |
| `CounterUpColor` / `CounterDownColor` | light blue / light purple | Dots in the counter badge |
| `NoticeDuration` | `2000` ms | How long the on/off badge stays visible |

**Changing keys:** `F8` is handled in `TraceRenderer.Attach`. `F6`, `F7`, `F9`, `F10` and `F12` are in the `switch` in `StreamTracerLoader.OnCanvasCreated`. Replace the `Keys.F…` values. Avoid keys that Grasshopper or Rhino already use.

**Changing depth steps:** edit `TraceEngine.DepthSteps`, for example `{ 0, 1, 2, 3, 5, 10 }`. `0` must stay first, since it means All.

---

## 8. Testing

| File | Purpose |
| --- | --- |
| `demo/StreamTracer_Test_Small.gh.gh` | About 10–20 components for quickly checking colours, the counter and every key |
| `demo/StreamTracer_Test_Large.gh.gh` | A large, messy definition with hidden wires and groups, used for the demo |
| `tools/make_big_test_file.py` | Generates about 1,200 wired components (40 rows × 30, plus 300 random cross-wires) for performance testing |

**Running the performance test**

1. Open Grasshopper with a new, empty file.
2. In Rhino, type `ScriptEditor`, open `tools/make_big_test_file.py` and press **Run**.
3. Select any component and pan or zoom. It should stay smooth. Try `F6`, `F7`, `F9`, `F10` and `F12` too.

**Arrangement verification**

Work on a duplicate demo file. Record the initial positions and wire connections. Test F12 at F7 depth All and depth 3 (both should still use depth 1), Shift+F12 at each depth, and Ctrl/Option+F12 with a manually selected subset. Test upstream-only and downstream-only modes. Place an unrelated component in the intended layout area to exercise collision avoidance. Verify that undo restores the original pivots, that existing wire connections remain unchanged, and that unrelated objects do not move. Groups and scribbles are not collision obstacles in the current search.

**Checklist before a release**

- [ ] Every key works on the small test file
- [ ] Panning and zooming stay smooth on the 1,200-component file
- [ ] Hidden and faint wires light up when they're in the chain
- [ ] Highlight is readable on both light and dark canvas colours
- [ ] Counter stays readable when zoomed far in and far out
- [ ] Selecting a cluster, a slider and a panel each works
- [ ] A definition with a loop doesn't freeze
- [ ] `F12`, `Shift+F12` and `Ctrl+F12` each arrange something different, and `Ctrl+Z` undoes each one
- [ ] Installed from `_PackageManager` on a clean machine

---

## 9. Building and releasing

### Build

Requires the [.NET SDK](https://dotnet.microsoft.com/download), version 8 or later (10 recommended). Visual Studio isn't needed: the project builds .NET Framework 4.8 using the `Microsoft.NETFramework.ReferenceAssemblies` package.

```bash
dotnet build StreamTracer/StreamTracer.csproj -c Release
```

Output: `StreamTracer/bin/Release/net48/StreamTracer.gha`. Close Rhino before rebuilding, because Windows locks the `.gha` while Rhino is running.

The project compiles against the first Rhino 8 release of Grasshopper (`8.0.23304.9001`), with the aim of supporting Rhino 8 releases. Rhino supplies the real Grasshopper libraries at runtime, so they aren't copied into the build.

### Release a new version

1. Raise the version number in **three places**, keeping them identical:
   - `StreamTracer/StreamTracer.csproj` → `<Version>`
   - `StreamTracer/StreamTracerInfo.cs` → `Version`
   - `StreamTracer/manifest.yml` → `version`
2. Build in Release mode.
3. Package:
   ```bash
   mkdir -p dist
   cp StreamTracer/bin/Release/net48/StreamTracer.gha StreamTracer/manifest.yml dist/
   cp StreamTracer/Resources/StreamTracer_128.png dist/icon.png
   cd dist
   yak build
   ```
   Yak's location: Windows `"C:\Program Files\Rhino 8\System\Yak.exe"`, Mac `"/Applications/Rhino 8.app/Contents/Resources/bin/yak"`.
4. Publish:
   ```bash
   yak login
   yak push <file>.yak
   ```
   To try a package without publishing it, push to the test server first: `yak push --source https://test.yak.rhino3d.com <file>.yak`.
5. Install from `_PackageManager` on a clean machine to confirm, then tag the actual new release version in Git (for example, `git tag v0.1.4 && git push origin v0.1.4` for a future 0.1.4 release).

A version number can only be published once, so always raise it before pushing.

---

## 10. Troubleshooting

| Problem | Fix |
| --- | --- |
| Nothing happens when I click a component | Press `F8`, since the tracer may be off. Check that the plugin loaded: *File → Special Folders → Components Folder* (manual install) or `_PackageManager` (package install). |
| Plugin doesn't load after a manual install | On Windows, right-click `StreamTracer.gha` → *Properties* → tick **Unblock**, then restart Rhino. |
| Every key seems to act twice, or the highlight looks doubled | Two copies are installed. Remove the manual copy from the Components Folder or uninstall the package. |
| Keys don't respond | Click the canvas so it has focus. On a Mac, hold `fn`. Another plugin may use the same key; change the keys (see [section 7](#7-customising)). |
| `F10` highlights the menu bar instead of zooming | Windows uses F10 for menus. Click the canvas and press F10 again, or move Zoom to another key. |
| The counter badge doesn't appear | It's hidden when there's no room to draw it without clipping or covering the selection. Zoom out slightly or pan so the selection isn't at the edge of the window. |
| Rhino shows "Stream Tracer: a drawing step failed and was turned off" | One drawing feature isn't supported on this system (most often on Mac). The rest keeps working. Restart Rhino to try again, and please report it with the message text. |
| The trace looks out of date after a change | Click the component again. If it persists, please report the steps, since document changes should refresh it automatically. |
| F12 does nothing or only older shortcuts work | Check canvas focus and function-key settings. Verify the installed GHA matches the freshly built file, remove duplicate Package Manager/manual copies, restart Rhino and inspect F2 command history after pressing F12. The current loader does not print a startup banner. |
| Ctrl+F12 does nothing on a Mac | macOS may use that shortcut. Use `Option+F12`, or free it in System Settings › Keyboard › Keyboard Shortcuts. |
| Rhino says "Stream Tracer something went wrong (...)" | A key hit something unexpected and stopped safely. If it mentions Ctrl+Z, press Ctrl+Z to put the boxes back. Please report the message. |
| A connection I expected isn't traced | See [Known limitations](#11-known-limitations): connections without a real wire (some "wireless" plugins) can't be followed. |

---

## 11. Known limitations

- **Rhino 8 only.** The plugin is compiled against Grasshopper for Rhino 8. It doesn't support Grasshopper 2.
- **Clusters are treated as one node.** The trace goes through a cluster's inputs and outputs but doesn't show what happens inside it.
- **Only real wires are followed.** Plugins that pass data without wires (named send/receive, global variables) aren't traced across that gap.
- **Settings reset on restart.** On/off, direction and depth always start as On, Both and All.
- **One counter.** With several components selected, the counter appears under the first one only and shows combined totals.
- **F9 replaces the selection.** After selecting a chain, the trace expands to that whole chain (see [3.5](#35-select-chain-f9)).
- **Arranging is automatic, not hand-made.** It reads left to right and by parts, but it won't match a definition arranged by hand, and groups and scribbles aren't moved.
- **No automatic extraction or persistent restore.** Layout may stay in place when it fits; it does not create groups. Undo restores positions while the undo record is available.
- **Collision scope.** The free-spot search checks other active objects, not groups or scribbles, and does not guarantee unobstructed wire routes.
- **Keyboard only.** There's no menu or right-click entry for the settings yet.

---

## 12. Roadmap

Ideas for future versions:

- **Extract and restore:** optionally group a traced chain, move it to a dedicated empty area and restore its original positions without relying on undo (proposed, not implemented).
- **One colour per selection:** with several components selected, give each chain its own colour so shared dependencies stand out
- **Colour by distance:** stronger colour close to the selection, lighter further away
- **Menu and right-click entries** for direction, depth, select and zoom, alongside the keys
- **Remember settings** between Rhino sessions
- **Trace inside clusters**
- **Pin a trace** so it stays visible while you select something else
- **Grasshopper 2 support**

---

## 13. Changelog

### 0.1.3

- Loader-handled key presses are protected: if something unexpected happens, Rhino's command line says so instead of Grasshopper showing an error
- Documentation: security and privacy section, arrange keys, changelog

### 0.1.2

- `F12` arranges the selected component and its direct neighbours, `Shift+F12` the whole chain, `Ctrl+F12` / `Option+F12` only the selection
- Left-to-right layout by data flow, split into parts, snapped to a 10 px grid, one undo step
- Moves the block to a free spot instead of overlapping other components; the view only pans, never zooms

### 0.1.1

- Description and icon: upstream blue, downstream purple

### 0.1.0: first release

- Upstream (teal) and downstream (purple) tracing with fade of unrelated objects
- Hidden and faint wires redrawn when they're part of the chain
- Screen-space counter badge (`N UP │ N DOWN`)
- `F8` on/off with corner badge
- `F6` direction modes, `F7` depth limit (All / 1 / 2 / 3)
- `F9` select chain, `F10` zoom to chain
- Result caching for large definitions; loop-safe graph walk
- Dark-canvas contrast edges
- Mac fallbacks: drawing steps that fail are turned off individually
- Published to the Rhino Package Manager as **StreamTracer**
