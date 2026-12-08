using System;
using System.Collections.Generic;
using System.Drawing;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;

namespace StreamTracer
{
    // Things you can do with the traced chain: select it (F9) or zoom to it (F10).
    // Both use the current depth limit and direction mode.
    public static class ChainActions
    {
        // Selects every object in the chain (selection + upstream + downstream).
        public static int SelectChain(GH_Canvas canvas)
        {
            var doc = canvas?.Document;
            if (doc == null) return 0;

            var chain = ChainIds(TraceEngine.Trace(doc));
            if (chain.Count == 0) return 0;

            int count = 0;
            foreach (var obj in doc.Objects)
            {
                if (obj.Attributes == null) continue;
                bool inChain = chain.Contains(obj.InstanceGuid);
                obj.Attributes.Selected = inChain;
                if (inChain) count++;
            }

            canvas.Refresh();
            return count;
        }

        // Zooms the canvas so the whole chain fits on screen, with a short animation.
        public static bool ZoomToChain(GH_Canvas canvas)
        {
            var doc = canvas?.Document;
            if (doc == null) return false;

            var chain = ChainIds(TraceEngine.Trace(doc));
            if (chain.Count == 0) return false;

            RectangleF? box = null;
            foreach (var obj in doc.Objects)
            {
                if (obj.Attributes == null || !chain.Contains(obj.InstanceGuid)) continue;
                var b = obj.Attributes.Bounds;
                box = box.HasValue ? RectangleF.Union(box.Value, b) : b;
            }
            if (!box.HasValue) return false;

            // Leave some breathing room around the chain
            var target = box.Value;
            float pad = Math.Max(40f, 0.1f * Math.Max(target.Width, target.Height));
            target.Inflate(pad, pad);

            var view = new GH_NamedView(canvas.Viewport.ScreenPort, target);
            view.SetToViewport(canvas, 300);
            return true;
        }

        private static HashSet<Guid> ChainIds(TraceResult r)
        {
            var ids = new HashSet<Guid>(r.Selected);
            ids.UnionWith(r.Upstream);
            ids.UnionWith(r.Downstream);
            return ids;
        }
    }
}
