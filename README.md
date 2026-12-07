# Computational_Hackathon_Team_Sanjana_Emmanuel

## Stream Tracer

A Grasshopper plugin for Rhino 8. Select any component: everything upstream lights up blue, everything downstream orange, and the rest of the canvas fades.

| Key | Action |
| --- | --- |
| F8 | Turn the tracer on / off |
| F6 | Direction: Both → Upstream only → Downstream only |
| F7 | Depth limit: All → 1 → 2 → 3 |
| F9 | Select the whole chain |
| F10 | Zoom to the chain |

On a Mac you may need `fn` + the F-key.

### Build

Needs the [.NET SDK 8](https://dotnet.microsoft.com/download).

```bash
cd StreamTracer
dotnet build -c Release
```

The plugin is written to `StreamTracer/bin/Release/net48/StreamTracer.gha`.

### Install for testing

In Grasshopper: File → Special Folders → Components Folder, copy `StreamTracer.gha` there and restart Rhino. On Windows, close Rhino before copying and tick "Unblock" in the file's Properties if it appears.

### Folders

- `StreamTracer/` — the plugin source (C#, .NET Framework 4.8, Grasshopper 8)

### Team

- Person A (logic & plugin): `TraceEngine.cs`, `ChainActions.cs`, `StreamTracerLoader.cs`, `StreamTracerInfo.cs`, `StreamTracer.csproj`
- Person B (visuals & demo): `TraceRenderer.cs`, demo `.gh` files, pitch slides
