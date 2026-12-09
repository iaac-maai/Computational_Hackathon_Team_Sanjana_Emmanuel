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

                    case Keys.F12 when e.Control:
                        int arranged = ChainLayout.ArrangeSelection(canvas);
                        Say(arranged > 0 ? $"arranged {arranged} selected objects {Where()}(Ctrl+Z to undo)" : "nothing selected to arrange");
                        break;

                    case Keys.F12 when e.Shift:
                        int all = ChainLayout.ArrangeChain(canvas, TraceEngine.MaxDepth);
                        Say(all > 0 ? $"arranged the whole chain, {all} objects {Where()}(depth {TraceEngine.DepthLabel(TraceEngine.MaxDepth)}, Ctrl+Z to undo)" : "nothing selected to arrange");
                        break;

                    case Keys.F12:
                        int near = ChainLayout.ArrangeChain(canvas, 1);
                        Say(near > 0 ? $"arranged {near} objects: selection + direct neighbours {Where()}(Ctrl+Z to undo)" : "nothing selected to arrange");
                        break;
                }
            };
        }

        private static string Where() => ChainLayout.LastShifted ? "moved to a free spot " : "";

        private static void Say(string message) => Rhino.RhinoApp.WriteLine("Stream Tracer " + message);
    }
}
