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

        // Steps from the selection to the far end of this wire (1 = wire touches the selection).
        public int Depth;
    }

    public sealed class TraceResult
    {
        public readonly HashSet<Guid> Selected = new HashSet<Guid>();
        public readonly HashSet<Guid> Upstream = new HashSet<Guid>();
        public readonly HashSet<Guid> Downstream = new HashSet<Guid>();
        public readonly List<Wire> Wires = new List<Wire>();

        // How many steps each node is from the selection (1 = directly connected).
        // A node can be both upstream and downstream (loops, several selected), so the two are kept apart.
        public readonly Dictionary<Guid, int> UpstreamDepth = new Dictionary<Guid, int>();
        public readonly Dictionary<Guid, int> DownstreamDepth = new Dictionary<Guid, int>();

        // The depth limit used for this trace. 0 = no limit (All).
        public int MaxDepth;

        // Which directions were traced for this result.
        public TraceDirection Direction = TraceDirection.Both;

        public bool IsEmpty => Selected.Count == 0;
    }

    public enum TraceDirection
    {
        Both,
        UpstreamOnly,
        DownstreamOnly
    }

    // Finds everything feeding into, and fed by, the selected objects.
    public static class TraceEngine
    {
        // Depth levels the user can cycle through. 0 = All.
        public static readonly int[] DepthSteps = { 0, 1, 2, 3 };

        // Current depth limit used by Trace(doc). Changed with the F7 key (see StreamTracerLoader).
        public static int MaxDepth = 0;

        public static string DepthLabel(int maxDepth) => maxDepth <= 0 ? "All" : maxDepth.ToString();

        // Moves MaxDepth to the next step: All -> 1 -> 2 -> 3 -> All
        public static int CycleDepth()
        {
            int i = Array.IndexOf(DepthSteps, MaxDepth);
            MaxDepth = DepthSteps[(i + 1) % DepthSteps.Length];
            return MaxDepth;
        }

        // Current direction used by Trace(doc). Changed with the F6 key (see StreamTracerLoader).
        public static TraceDirection Direction = TraceDirection.Both;

        public static string DirectionLabel(TraceDirection d) =>
            d == TraceDirection.UpstreamOnly ? "Upstream only" :
            d == TraceDirection.DownstreamOnly ? "Downstream only" : "Both";

        // Moves Direction to the next mode: Both -> Upstream only -> Downstream only -> Both
        public static TraceDirection CycleDirection()
        {
            Direction = (TraceDirection)(((int)Direction + 1) % 3);
            return Direction;
        }

        public static TraceResult Trace(GH_Document doc) => Trace(doc, MaxDepth, Direction);

        public static TraceResult Trace(GH_Document doc, int maxDepth) => Trace(doc, maxDepth, TraceDirection.Both);

        public static TraceResult Trace(GH_Document doc, int maxDepth, TraceDirection direction)
        {
            var result = new TraceResult { MaxDepth = Math.Max(0, maxDepth), Direction = direction };
            if (doc == null) return result;

            try
            {
                var starts = new List<IGH_DocumentObject>();
                foreach (var obj in doc.SelectedObjects())
                {
                    // Components (clusters count as components) and standalone params
                    // (sliders, panels, curve params...). Groups, scribbles etc. are ignored.
                    if (obj is IGH_Component || obj is IGH_Param)
                    {
                        if (result.Selected.Add(obj.InstanceGuid))
                            starts.Add(obj);
                    }
                }
                if (starts.Count == 0) return result;

                if (direction != TraceDirection.DownstreamOnly)
                    Walk(starts, result, upstream: true);
                if (direction != TraceDirection.UpstreamOnly)
                    Walk(starts, result, upstream: false);
            }
            catch (Exception)
            {
                // Never let a bad object break canvas painting: draw whatever we found so far.
            }
            return result;
        }

        // Breadth-first walk, one level at a time so each node gets its shortest distance.
        // The visited set stops loops (cycles) from running forever.
        private static void Walk(List<IGH_DocumentObject> starts, TraceResult r, bool upstream)
        {
            var visited = upstream ? r.Upstream : r.Downstream;
            var depths = upstream ? r.UpstreamDepth : r.DownstreamDepth;
            var seenWires = new HashSet<string>();
            int limit = r.MaxDepth;

            var level = new List<IGH_DocumentObject>(starts);
            int depth = 0;

            while (level.Count > 0 && (limit <= 0 || depth < limit))
            {
                depth++;
                var next = new List<IGH_DocumentObject>();

                foreach (var node in level)
                {
                    foreach (var param in upstream ? Inputs(node) : Outputs(node))
                    {
                        var links = upstream ? param.Sources : param.Recipients;
                        if (links == null) continue;

                        foreach (var other in links)
                        {
                            if (other == null) continue;

                            var from = upstream ? other : param;
                            var to = upstream ? param : other;

                            if (seenWires.Add(from.InstanceGuid + ">" + to.InstanceGuid))
                                r.Wires.Add(new Wire { From = from, To = to, IsUpstream = upstream, Depth = depth });

                            // The component (or standalone param) that owns the param on the other end
                            var owner = other.Attributes?.GetTopLevel?.DocObject;
                            if (owner == null) continue;
                            if (r.Selected.Contains(owner.InstanceGuid)) continue;

                            if (visited.Add(owner.InstanceGuid))
                            {
                                depths[owner.InstanceGuid] = depth;
                                next.Add(owner);
                            }
                        }
                    }
                }

                level = next;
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
