using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Undo;
using Grasshopper.Kernel.Undo.Actions;

namespace StreamTracer
{
    // F12: tidies up the selected component and its direct neighbours (1 step each way).
    // Shift+F12: the same for the whole traced chain (depth = the F7 setting, "All" by default).
    // Both put the chain into columns by depth.
    // Upstream goes to the left (ring 1 next to the selection, ring 2 further left...),
    // downstream goes to the right. The selected component stays where it is.
    // F6 / F7 apply, so with "Upstream only" F12 arranges only what comes before.
    //
    // Ctrl+F12: arranges ONLY the selected objects (no tracing). Each one goes in a column
    // by how many selected steps come before it (sources on the left), starting where the
    // selection already is. Nothing outside the selection moves.
    //
    // Both are one undo step, so Ctrl+Z puts everything back.
    public static class ChainLayout
    {
        private const float GapX = 100f;   // space between columns
        private const float GapY = 30f;   // space between boxes in one column

        // ---------- F12 / Shift+F12: arrange the traced chain ----------
        // maxDepth: 1 = only direct neighbours, 0 = the whole chain
        public static int ArrangeChain(GH_Canvas canvas, int maxDepth)
        {
            var doc = canvas?.Document;
            if (doc == null) return 0;

            var r = TraceEngine.Trace(doc, maxDepth, TraceEngine.Direction);
            if (r.IsEmpty) return 0;

            // Put every object of the chain in a column (its "ring").
            var column = new Dictionary<Guid, int>();
            foreach (var id in r.Selected) column[id] = 0;
            foreach (var id in r.Upstream)
            {
                if (column.ContainsKey(id)) continue;
                int up = r.UpstreamDepth.TryGetValue(id, out var u) ? u : 1;
                // Found both ways (a loop, or several selected)? Use the closer side.
                if (r.Downstream.Contains(id) && r.DownstreamDepth.TryGetValue(id, out var d) && d < up)
                    column[id] = d;
                else
                    column[id] = -up;
            }
            foreach (var id in r.Downstream)
            {
                if (column.ContainsKey(id)) continue;
                column[id] = r.DownstreamDepth.TryGetValue(id, out var d) ? d : 1;
            }

            // The real canvas objects, skipping anything without a box
            var objects = new Dictionary<Guid, IGH_DocumentObject>();
            foreach (var id in column.Keys)
            {
                var obj = doc.FindObject(id, true);
                if (obj?.Attributes != null) objects[id] = obj;
            }
            if (objects.Count == 0) return 0;

            var neighbours = objects.Keys.ToDictionary(k => k, k => new List<Guid>());
            foreach (var w in r.Wires)
                Link(neighbours, Owner(w.From), Owner(w.To));

            Layout(canvas, doc, objects, column, neighbours, keepAnchor: true, undoName: "Arrange chain");
            return objects.Count;
        }

        // ---------- Ctrl+F12: arrange only the selection ----------
        public static int ArrangeSelection(GH_Canvas canvas)
        {
            var doc = canvas?.Document;
            if (doc == null) return 0;

            // Selected components and params (skip groups, scribbles and other things without wires)
            var objects = new Dictionary<Guid, IGH_DocumentObject>();
            foreach (var obj in doc.SelectedObjects())
                if (obj is IGH_ActiveObject && obj.Attributes != null)
                    objects[obj.InstanceGuid] = obj;
            if (objects.Count == 0) return 0;

            // Wires between selected objects: source -> target
            var inputs = objects.Keys.ToDictionary(k => k, k => new List<Guid>());
            var neighbours = objects.Keys.ToDictionary(k => k, k => new List<Guid>());
            foreach (var obj in objects.Values)
            {
                foreach (var p in InputParams(obj))
                    foreach (var src in p.Sources)
                    {
                        var from = Owner(src);
                        if (from == null || from == obj.InstanceGuid || !objects.ContainsKey(from.Value)) continue;
                        inputs[obj.InstanceGuid].Add(from.Value);
                        Link(neighbours, from, obj.InstanceGuid);
                    }
            }

            // Column = longest chain of selected objects that feeds it (sources are column 0).
            // Grasshopper doesn't allow loops, but stop after N rounds just in case.
            var column = objects.Keys.ToDictionary(k => k, k => 0);
            for (int round = 0; round < objects.Count; round++)
            {
                bool changed = false;
                foreach (var id in objects.Keys)
                    foreach (var from in inputs[id])
                        if (column[from] + 1 > column[id]) { column[id] = column[from] + 1; changed = true; }
                if (!changed) break;
            }

            Layout(canvas, doc, objects, column, neighbours, keepAnchor: false, undoName: "Arrange selection");
            return objects.Count;
        }

        // ---------- shared layout ----------
        // keepAnchor = true: column 0 stays exactly where it is, the others go around it.
        // keepAnchor = false: everything moves; the result starts at the selection's current left edge.
        private static void Layout(GH_Canvas canvas, GH_Document doc,
            Dictionary<Guid, IGH_DocumentObject> objects, Dictionary<Guid, int> column,
            Dictionary<Guid, List<Guid>> neighbours, bool keepAnchor, string undoName)
        {
            // 1. Order inside each column: start from today's height on the canvas,
            //    then nudge each box towards the average height of its neighbours (a few passes),
            //    so wires cross less.
            var columns = objects.Keys
                .GroupBy(id => column[id])
                .ToDictionary(g => g.Key, g => g.OrderBy(id => CenterY(objects[id])).ToList());
            var keys = columns.Keys.OrderBy(k => k).ToList();

            var rank = new Dictionary<Guid, float>();
            foreach (var c in columns.Values) for (int i = 0; i < c.Count; i++) rank[c[i]] = i;

            for (int pass = 0; pass < 4; pass++)
            {
                var order = pass % 2 == 0 ? keys : Enumerable.Reverse(keys).ToList();
                foreach (var k in order)
                {
                    if (keepAnchor && k == 0) continue; // keep the selection's own order
                    var list = columns[k];
                    var score = list.ToDictionary(id => id, id =>
                    {
                        var near = neighbours[id].Where(n => column[n] != k).ToList();
                        return near.Count == 0 ? rank[id] : near.Average(n => rank[n]);
                    });
                    columns[k] = list.OrderBy(id => score[id]).ThenBy(id => rank[id]).ToList();
                    for (int i = 0; i < columns[k].Count; i++) rank[columns[k][i]] = i;
                }
            }

            // 2. Work out where each column goes.
            var widths = columns.ToDictionary(c => c.Key, c => c.Value.Max(id => objects[id].Attributes.Bounds.Width));
            int baseKey = keepAnchor ? 0 : keys.First();
            var anchorBox = keepAnchor && columns.ContainsKey(0)
                ? Union(columns[0].Select(id => objects[id].Attributes.Bounds))
                : Union(objects.Values.Select(o => o.Attributes.Bounds));
            float centerY = anchorBox.Top + anchorBox.Height / 2f;

            var columnLeft = new Dictionary<int, float> { [baseKey] = anchorBox.Left };
            if (!widths.ContainsKey(baseKey)) widths[baseKey] = anchorBox.Width;
            for (int k = baseKey + 1; k <= keys.Last(); k++)
                columnLeft[k] = columnLeft[k - 1] + Width(widths, k - 1) + GapX;
            for (int k = baseKey - 1; k >= keys.First(); k--)
                columnLeft[k] = columnLeft[k + 1] - GapX - Width(widths, k);

            // 3. Work out where every box will go, without moving anything yet.
            var target = new Dictionary<Guid, RectangleF>();
            foreach (var k in keys)
            {
                var list = columns[k];
                float total = list.Sum(id => objects[id].Attributes.Bounds.Height) + GapY * (list.Count - 1);
                float y = centerY - total / 2f;

                foreach (var id in list)
                {
                    var b = objects[id].Attributes.Bounds;
                    if (keepAnchor && k == 0)
                        target[id] = b; // the selection stays where it is...
                    else
                    {
                        // Upstream columns line up on their right edge, the rest on their left edge,
                        // so the wires between columns are short and even.
                        float x = k < 0 ? columnLeft[k] + widths[k] - b.Width : columnLeft[k];
                        target[id] = new RectangleF(x, y, b.Width, b.Height);
                    }
                    y += b.Height + GapY;
                }
            }

            // 4. Would the new layout land on top of components that are not being arranged?
            //    Then move the whole block (selection included) to the nearest free spot.
            var others = new List<RectangleF>();
            foreach (var obj in doc.Objects)
                if (obj is IGH_ActiveObject && obj.Attributes != null && !objects.ContainsKey(obj.InstanceGuid))
                    others.Add(obj.Attributes.Bounds);

            var offset = FindFreeOffset(target.Values.ToList(), others);
            LastShifted = offset != PointF.Empty;

            // 5. One undo record for the whole move, then move every box.
            var record = new GH_UndoRecord(undoName);
            foreach (var obj in objects.Values)
                record.AddAction(new GH_PivotAction(obj));
            doc.UndoServer.PushUndoRecord(record);

            foreach (var pair in target)
            {
                var att = objects[pair.Key].Attributes;
                var b = att.Bounds;
                float dx = pair.Value.Left + offset.X - b.Left;
                float dy = pair.Value.Top + offset.Y - b.Top;
                if (dx == 0f && dy == 0f) continue;
                att.Pivot = new PointF(att.Pivot.X + dx, att.Pivot.Y + dy);
                att.ExpireLayout();
                att.PerformLayout();
            }

            // Select the arranged objects so they can be dragged somewhere else in one go.
            foreach (var obj in doc.Objects)
                if (obj.Attributes != null)
                    obj.Attributes.Selected = objects.ContainsKey(obj.InstanceGuid);

            TraceEngine.Invalidate();
            canvas.Refresh();

            // If the block went somewhere else, fly the view there so it's easy to find.
            if (LastShifted)
            {
                try
                {
                    var box = Union(objects.Values.Select(o => o.Attributes.Bounds));
                    box.Inflate(60f, 60f);
                    new GH_NamedView(canvas.Viewport.ScreenPort, box).SetToViewport(canvas, 300);
                }
                catch (Exception) { /* zooming is only a nicety */ }
            }
        }

        // True if the last arrange had to move the whole block to a free spot.
        public static bool LastShifted { get; private set; }

        // Finds how far to move the block so no box overlaps another component.
        // Empty = it already fits where it is.
        private static PointF FindFreeOffset(List<RectangleF> block, List<RectangleF> others)
        {
            const float Margin = 10f, Step = 40f, Reach = 4000f;
            var blockBox = Union(block);

            bool Fits(float dx, float dy)
            {
                foreach (var t in block)
                {
                    var r = new RectangleF(t.X + dx - Margin, t.Y + dy - Margin, t.Width + 2 * Margin, t.Height + 2 * Margin);
                    foreach (var o in others)
                        if (r.IntersectsWith(o)) return false;
                }
                return true;
            }

            if (Fits(0, 0)) return PointF.Empty;
            for (float d = Step; d <= Reach; d += Step)   // down, up, further down, further up...
            {
                if (Fits(0, d)) return new PointF(0, d);
                if (Fits(0, -d)) return new PointF(0, -d);
            }
            for (float d = Step; d <= Reach; d += Step)   // then to the right
                if (Fits(d, 0)) return new PointF(d, 0);

            // Nothing free nearby: just below everything else on the canvas.
            var all = Union(others);
            return new PointF(0, all.Bottom + 100f - blockBox.Top);
        }

        // The inputs of a component, or the param itself if it's a loose param (slider, panel...)
        private static IEnumerable<IGH_Param> InputParams(IGH_DocumentObject obj)
        {
            if (obj is IGH_Component c) return c.Params.Input;
            if (obj is IGH_Param p) return new[] { p };
            return Enumerable.Empty<IGH_Param>();
        }

        // The canvas object that owns a param (the component for a component input/output)
        private static Guid? Owner(IGH_Param p) => p?.Attributes?.GetTopLevel?.DocObject?.InstanceGuid;

        private static void Link(Dictionary<Guid, List<Guid>> neighbours, Guid? a, Guid? b)
        {
            if (a == null || b == null || a == b) return;
            if (!neighbours.ContainsKey(a.Value) || !neighbours.ContainsKey(b.Value)) return;
            neighbours[a.Value].Add(b.Value);
            neighbours[b.Value].Add(a.Value);
        }

        private static float Width(Dictionary<int, float> widths, int k) => widths.TryGetValue(k, out var w) ? w : 0f;

        private static float CenterY(IGH_DocumentObject obj)
        {
            var b = obj.Attributes.Bounds;
            return b.Top + b.Height / 2f;
        }

        private static RectangleF Union(IEnumerable<RectangleF> boxes)
        {
            RectangleF? box = null;
            foreach (var b in boxes) box = box.HasValue ? RectangleF.Union(box.Value, b) : b;
            return box ?? RectangleF.Empty;
        }
    }
}
