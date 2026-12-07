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
        }
    }
}
