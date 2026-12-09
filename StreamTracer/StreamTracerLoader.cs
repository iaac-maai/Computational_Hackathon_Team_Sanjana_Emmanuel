using System.Windows.Forms;
using Grasshopper;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;

namespace StreamTracer
{
    // Runs once when Grasshopper loads, so no component is needed on the canvas.
    public class StreamTracerLoader : GH_AssemblyPriority
    {
        private static readonly TraceRenderer Renderer = new TraceRenderer();
        private static bool _hooked;

        public override GH_LoadingInstruction PriorityLoad()
        {
            Instances.CanvasCreated += OnCanvasCreated;

            // In case the canvas already exists when we load
            if (Instances.ActiveCanvas != null)
                OnCanvasCreated(Instances.ActiveCanvas);

            return GH_LoadingInstruction.Proceed;
        }

        private static void OnCanvasCreated(GH_Canvas canvas)
        {
            if (_hooked || canvas == null) return;
            _hooked = true;
            Renderer.Attach(canvas);

            // F6 direction, F7 depth, F9 select chain, F10 zoom to chain, F12 arrange neighbours, Shift+F12 arrange whole chain, Ctrl+F12 arrange selection (F8 on/off lives in TraceRenderer)
            canvas.KeyDown += (s, e) =>
            {
                // Never let a key press throw into Grasshopper: report it on the command line instead.
                try
                {
                    switch (e.KeyCode)
                    {
                        case Keys.F6:
                            var dir = TraceEngine.CycleDirection();
                            Say("direction: " + TraceEngine.DirectionLabel(dir));
                            canvas.Refresh();
                            break;

                        case Keys.F7:
                            int depth = TraceEngine.CycleDepth();
                            Say("depth: " + TraceEngine.DepthLabel(depth));
                            canvas.Refresh();
                            break;

                        case Keys.F9:
                            int n = ChainActions.SelectChain(canvas);
                            Say(n > 0 ? $"selected {n} objects" : "nothing selected to trace");
                            break;

                        case Keys.F10:
                            if (!ChainActions.ZoomToChain(canvas)) Say("nothing selected to zoom to");
                            break;

                        // Ctrl+F12 (Option+F12 also works, in case the Mac sends Ctrl differently)
                        case Keys.F12 when e.Control || e.Alt:
                            Arranged(ChainLayout.ArrangeSelection(canvas), "your selection (Ctrl+F12)");
                            break;

                        case Keys.F12 when e.Shift:
                            Arranged(ChainLayout.ArrangeChain(canvas, TraceEngine.MaxDepth),
                                $"whole chain, depth {TraceEngine.DepthLabel(TraceEngine.MaxDepth)} (Shift+F12)");
                            break;

                        case Keys.F12:
                            Arranged(ChainLayout.ArrangeChain(canvas, 1), "direct neighbours (F12)");
                            break;
                    }
                }
                catch (System.Exception ex)
                {
                    Say("something went wrong (" + ex.Message + ")" + (ex.Message.Contains("Ctrl+Z") ? "" : ", nothing else was changed"));
                }
            };
        }

        private static void Arranged(int count, string what)
        {
            if (count == 0) { Say("nothing selected to arrange"); return; }
            Say($"arranged {count} objects: {what}" +
                (ChainLayout.LastShifted ? ", moved to a free spot" : "") +
                ". Ctrl+Z to undo, F9 to select the chain and drag it");
        }

        private static void Say(string message) => Rhino.RhinoApp.WriteLine("Stream Tracer " + message);
    }
}
