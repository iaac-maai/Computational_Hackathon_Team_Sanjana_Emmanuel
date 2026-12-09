using System;
using System.Drawing;
using Grasshopper.Kernel;

namespace StreamTracer
{
    // Tells Grasshopper who made this plugin. Every .gha needs exactly one.
    public class StreamTracerInfo : GH_AssemblyInfo
    {
        private static Bitmap _icon;

        public override string Name => "Stream Tracer";
        public override string Version => "0.1.2";
        public override Bitmap Icon => _icon ?? (_icon = LoadIcon());
        public override string Description =>
            "Select a component: everything upstream lights up blue, everything downstream purple, the rest fades. " +
            "F8 on/off, F6 direction, F7 depth, F9 select chain, F10 zoom to chain, F12 arrange neighbours, Shift+F12 arrange whole chain, Ctrl+F12 arrange selection.";
        public override Guid Id => new Guid("f68eeb18-bd1e-4f51-8bd1-9e79a423b6e8");
        public override string AuthorName => "Sanjana & Emmanuel (IAAC MAAI)";
        public override string AuthorContact => "https://github.com/iaac-maai/Computational_Hackathon_Team_Sanjana_Emmanuel";

        // The 24x24 icon is embedded in the .gha (see StreamTracer.csproj)
        private static Bitmap LoadIcon()
        {
            try
            {
                var stream = typeof(StreamTracerInfo).Assembly.GetManifestResourceStream("StreamTracer.Icon24.png");
                return stream == null ? null : new Bitmap(stream);
            }
            catch
            {
                return null;
            }
        }
    }
}
