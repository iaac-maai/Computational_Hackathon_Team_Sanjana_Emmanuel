using System;
using System.Drawing;
using Grasshopper.Kernel;

namespace StreamTracer
{
    // Tells Grasshopper who made this plugin. Every .gha needs exactly one.
    public class StreamTracerInfo : GH_AssemblyInfo
    {
        public override string Name => "Stream Tracer";
        public override Bitmap Icon => null;
        public override string Description =>
            "Select a component: everything upstream lights up blue, everything downstream orange, the rest fades. Press F8 on the canvas to toggle.";
        public override Guid Id => new Guid("f68eeb18-bd1e-4f51-8bd1-9e79a423b6e8");
        public override string AuthorName => "Your Team Name";
        public override string AuthorContact => "you@example.com";
    }
}
