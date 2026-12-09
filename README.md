# Stream Tracer

**Trace dependencies. Understand data flow. Organise your Grasshopper canvas.**

Version 0.1.3 · Rhino 8 · Grasshopper 1

Stream Tracer is a Grasshopper plugin for Rhino 8. Select any component and its whole chain lights up: everything feeding into it (upstream) in blue, everything it feeds (downstream) in purple, and the rest of the canvas fades back. It answers the two questions that slow down every large script: *"where does this come from?"* and *"what breaks if I change it?"*

There's no component to place. Once it's installed, it works on every canvas.

Built by Sanjana and Emmanuel at the IAAC MAAI Computational Hackathon 2026.

---

## Features

- **Full upstream and downstream tracing:** follows the chain all the way to the first slider and the last output, however long the script is
- **Fades everything else** so the chain stands out, including wires that are hidden or faint
- **Counter badge** under the selection showing how many components are upstream and downstream
- **Depth limit:** show the whole chain, or only the components 1, 2 or 3 steps away
- **Direction modes:** both directions, upstream only, or downstream only
- **Select chain** and **Zoom to chain** with one key each
- **Arrange:** tidy the selected component's neighbours, its whole chain, or just your selection into a clean left-to-right flow (one undo step)
- **Works with multiple selections**, clusters, sliders, panels and other standalone parameters
- **Safe on large files:** results are cached, so panning and zooming stay smooth (tested with about 1,200 components), and graph traversal uses visited sets to avoid endless loops

## Install

1. In Rhino 8, type `_PackageManager`.
2. Search for **StreamTracer** and click **Install**.
3. Restart Rhino and open Grasshopper.

## Use

Click any component on the canvas. Click empty canvas to clear the trace.

| Key | Action |
| --- | --- |
| `F8` | Turn the tracer on or off |
| `F6` | Cycle direction: Both → Upstream only → Downstream only |
| `F7` | Cycle depth limit: All → 1 → 2 → 3 |
| `F9` | Select the whole traced chain |
| `F10` | Zoom the canvas to fit the traced chain |
| `F12` | Arrange the selected component and its direct neighbours (one step in the active F6 direction) into a left-to-right flow. Selection is kept. Ctrl+Z undoes it |
| `Shift+F12` | Arrange the whole traced chain into a left-to-right flow (follows F6 direction and F7 depth). Ctrl+Z undoes it |
| `Ctrl+F12` (or `Option+F12`) | Arrange only the selected objects (inputs left, results right, separate parts in bands). Only selected components and parameters move. Ctrl+Z undoes it |

- The keys only work when the Grasshopper canvas has focus, so click the canvas first.
- On a Mac you may need to hold `fn` with the F-key.
- F6, F7, F9, F10 and F12 confirm what they did in Rhino's command line, and F8 shows an on/off badge in the corner of the canvas.
- Stream Tracer never changes your data, wires or results. Only the F12 keys move boxes on the canvas, always as one undo step, so Grasshopper will mark the file as modified.

| Colour | Meaning |
| --- | --- |
| Lime glow | The selected component |
| Blue | Upstream: everything that feeds into the selection |
| Purple | Downstream: everything the selection feeds |
| Faded | Not connected to the selection |

The full user guide, how it works, and troubleshooting are in **[docs/DOCUMENTATION.md](docs/DOCUMENTATION.md)**.

## Arrange and restore a layout

1. Select a component and choose the direction with `F6`.
2. Press `F12` for direct neighbours, or set the depth with `F7` and press `Shift+F12` for a larger chain.
3. The layout attempts to align inputs on the left and outputs on the right, separating disconnected parts into bands. It keeps the original anchor when possible and shifts the block if it would overlap other active objects.
4. Press `Ctrl+Z` immediately to undo the arrangement. To group or move a chain manually, use `F9` with the appropriate depth and direction, then Grasshopper’s native grouping or drag controls.

Automatic group creation, forced extraction to an empty area and a dedicated restore shortcut are not implemented in v0.1.3. `F11` has no Stream Tracer action.

## Security and privacy

- No network access, no telemetry: nothing is sent or downloaded.
- The plugin source contains no explicit file persistence; its icon is an embedded resource. Saving a modified definition is handled by Grasshopper.
- Your data, wires and results are never changed; the F12 keys only move boxes (one undo step).
- Like every Grasshopper plugin, it runs with Rhino's permissions. The code is open source here, and the intended package distribution channel is the official Rhino Package Manager. See [DOCUMENTATION.md, section 5.7](docs/DOCUMENTATION.md#57-security-and-privacy).

## Build from source

You need the [.NET SDK](https://dotnet.microsoft.com/download) (version 8 or later; 10 is recommended).

```bash
dotnet build StreamTracer/StreamTracer.csproj -c Release
```

This creates `StreamTracer/bin/Release/net48/StreamTracer.gha`.

**Install your own build for testing.** In Grasshopper, go to *File → Special Folders → Components Folder*, copy `StreamTracer.gha` there, and restart Rhino. On Windows, close Rhino before copying, and tick **Unblock** in the file's *Properties* if that option appears. Uninstall the Package Manager version first so Grasshopper doesn't load two copies.

**Package a release** for the Rhino Package Manager:

```bash
mkdir -p dist
cp StreamTracer/bin/Release/net48/StreamTracer.gha StreamTracer/manifest.yml dist/
cp StreamTracer/Resources/StreamTracer_128.png dist/icon.png
cd dist
yak build
```

Yak ships with Rhino: on Windows it's `"C:\Program Files\Rhino 8\System\Yak.exe"`, and on a Mac it's `"/Applications/Rhino 8.app/Contents/Resources/bin/yak"`. Publish with `yak login`, then `yak push <file>.yak`. Raise the version number in `manifest.yml`, `StreamTracer.csproj` and `StreamTracerInfo.cs` before each new release.

## Testing the current build

Use a copy of [the small demo](demo/StreamTracer_Test_Small.gh.gh) first, then [the large demo](demo/StreamTracer_Test_Large.gh.gh). Verify all three arrangement modes, collision avoidance, unchanged wire connections and undo. See the [release checklist](docs/DOCUMENTATION.md#8-testing). The source version is 0.1.3; availability of that exact version in Package Manager and runtime behaviour on your machine must be checked separately.

## Repository layout

```
StreamTracer/            Plugin source (C#, .NET Framework 4.8, Grasshopper 8)
  TraceEngine.cs         Finds the chain: graph walk, depth, direction, caching
  TraceRenderer.cs       Draws the highlight, fade, counter and on/off badge
  ChainActions.cs        Select chain (F9) and zoom to chain (F10)
  ChainLayout.cs         Arrange neighbours (F12) / whole chain (Shift+F12) / selection (Ctrl+F12) into columns
  StreamTracerLoader.cs  Hooks into the canvas when Grasshopper starts; F6, F7, F9, F10, F12 keys
  StreamTracerInfo.cs    Plugin name, version, author, icon
  manifest.yml           Package Manager listing
  Resources/             Icons (24 px for Grasshopper, 128 px for the Package Manager)
demo/                    Small and large test definitions
tools/                   make_big_test_file.py: generates a 1,200-component test canvas
docs/DOCUMENTATION.md    User guide and technical documentation
```

## Team

Sanjana and Emmanuel, IAAC MAAI.

| Role | Owns |
| --- | --- |
| Person A: logic and plugin | `TraceEngine.cs`, `ChainActions.cs`, `StreamTracerLoader.cs`, `StreamTracerInfo.cs`, `StreamTracer.csproj` |
| Person B: visuals and demo | `TraceRenderer.cs`, demo files, pitch |

## License

[MIT](LICENSE) © 2026 IAAC – MAAI
