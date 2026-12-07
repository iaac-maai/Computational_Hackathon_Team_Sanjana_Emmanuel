using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace StreamTracer
{
    public sealed class Wire
    {
        public IGH_Param From;
        public IGH_Param To;
        public bool IsUpstream;
    }

    public sealed class TraceResult
    {
        public readonly HashSet<Guid> Selected = new HashSet<Guid>();
        public readonly HashSet<Guid> Upstream = new HashSet<Guid>();
        public readonly HashSet<Guid> Downstream = new HashSet<Guid>();
        public readonly List<Wire> Wires = new List<Wire>();

        public bool IsEmpty => Selected.Count == 0;
    }

    // Finds everything feeding into, and fed by, the selected objects.
    public static class TraceEngine
    {
        public static TraceResult Trace(GH_Document doc)
        {
            var result = new TraceResult();
            if (doc == null) return result;

            var starts = new List<IGH_DocumentObject>();
            foreach (var obj in doc.SelectedObjects())
            {
                // Only components and standalone params (sliders, panels, curve params...).
                // Groups, scribbles etc. are ignored.
                if (obj is IGH_Component || obj is IGH_Param)
                {
                    starts.Add(obj);
                    result.Selected.Add(obj.InstanceGuid);
                }
            }
            if (starts.Count == 0) return result;

            Walk(starts, result, upstream: true);
            Walk(starts, result, upstream: false);
            return result;
        }

        // Breadth-first walk. The visited set stops loops from running forever.
        private static void Walk(List<IGH_DocumentObject> starts, TraceResult r, bool upstream)
        {
            var visited = upstream ? r.Upstream : r.Downstream;
            var seenWires = new HashSet<string>();
            var queue = new Queue<IGH_DocumentObject>(starts);

            while (queue.Count > 0)
            {
                var node = queue.Dequeue();

                foreach (var param in upstream ? Inputs(node) : Outputs(node))
                {
                    var links = upstream ? param.Sources : param.Recipients;

                    foreach (var other in links)
                    {
                        var from = upstream ? other : param;
                        var to = upstream ? param : other;

                        if (seenWires.Add(from.InstanceGuid + ">" + to.InstanceGuid))
                            r.Wires.Add(new Wire { From = from, To = to, IsUpstream = upstream });

                        // The component (or standalone param) that owns the param on the other end
                        var owner = other.Attributes?.GetTopLevel?.DocObject;
                        if (owner == null) continue;
                        if (r.Selected.Contains(owner.InstanceGuid)) continue;

                        if (visited.Add(owner.InstanceGuid))
                            queue.Enqueue(owner);
                    }
                }
            }
        }

        private static IEnumerable<IGH_Param> Inputs(IGH_DocumentObject obj)
        {
            if (obj is IGH_Component c) return c.Params.Input;
            if (obj is IGH_Param p) return new[] { p };
            return Array.Empty<IGH_Param>();
        }

        private static IEnumerable<IGH_Param> Outputs(IGH_DocumentObject obj)
        {
            if (obj is IGH_Component c) return c.Params.Output;
            if (obj is IGH_Param p) return new[] { p };
            return Array.Empty<IGH_Param>();
        }
    }
}
