#! python3
"""
A6 performance test: fills the open Grasshopper canvas with ~1,200 wired components.

How to use (Rhino 8, Windows or Mac):
  1. Open Grasshopper with a NEW, empty file.
  2. In Rhino type  ScriptEditor , open this file and press Run (or use _RunPythonScript).
  3. Select any component and pan/zoom: it should stay smooth. Try F6, F7, F9, F10 too.
  4. Save the file as demo/perf_1200.gh if you want to keep it.
"""
import random
import System.Drawing as sd
import Grasshopper as gh

CHAINS = 40          # rows
LENGTH = 30          # components per row  -> 40 x 30 = 1,200 components
CROSS_WIRES = 300    # random extra wires between rows, so chains branch and merge
DX, DY = 120, 70     # spacing on the canvas

canvas = gh.Instances.ActiveCanvas
if canvas is None or canvas.Document is None:
    raise Exception("Open Grasshopper with an empty file first.")
doc = canvas.Document

proxy = gh.Instances.ComponentServer.FindObjectByName("Addition", True, True)
if proxy is None:
    raise Exception("Could not find the Addition component.")

random.seed(1)
was_enabled = gh.Kernel.GH_Document.EnableSolutions
gh.Kernel.GH_Document.EnableSolutions = False
try:
    grid = []
    for row in range(CHAINS):
        line = []
        for col in range(LENGTH):
            comp = proxy.CreateInstance()
            comp.CreateAttributes()
            comp.Attributes.Pivot = sd.PointF(col * DX, row * DY)
            doc.AddObject(comp, False)
            if col > 0:
                comp.Params.Input[0].AddSource(line[-1].Params.Output[0])
            line.append(comp)
        grid.append(line)

    for _ in range(CROSS_WIRES):
        row = random.randrange(CHAINS)
        col = random.randrange(1, LENGTH)
        other = random.randrange(CHAINS)
        src = grid[other][col - 1]
        dst = grid[row][col]
        if not dst.Params.Input[1].Sources.Contains(src.Params.Output[0]):
            dst.Params.Input[1].AddSource(src.Params.Output[0])
finally:
    gh.Kernel.GH_Document.EnableSolutions = was_enabled

doc.NewSolution(False)
canvas.Refresh()
print("Stream Tracer test: added %d components" % (CHAINS * LENGTH))
