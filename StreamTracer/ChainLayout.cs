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
    // Tidies components into a left-to-right flow, like a hand-made clean definition:
    //   F12        the selected component + its direct neighbours (1 step each way)
    //   Shift+F12  the whole traced chain (depth = the F7 setting, "All" by default)
    //   Ctrl+F12   only the selected objects (no tracing)
    // F6 direction applies to F12 and Shift+F12.
    //
    // How the layout works:
    //   - Parts: objects that are wired together form a "part"; each part gets its own band,
    //     and the bands are stacked top to bottom with empty space between them.
    //   - Columns: inside a part, each box goes in the column after the last thing that feeds it,
    //     so inputs (sliders, panels...) are on the far left and results on the right.
    //   - Heights: each box sits at the height of what feeds it, so wires run almost straight.
    //     Boxes with no inputs line up with what they feed.
    //   - Everything snaps to a 10 px grid.
    //   - The selected component stays put (F12 / Shift+F12) unless the result would land on
    //     top of other components; then the whole block moves to the nearest free spot.
    // Every arrange is one undo step, so Ctrl+Z puts everything back.
    public static class ChainLayout
    {
        private const float GapX = 120f;     // space between columns
        private const float GapY = 20f;      // space between boxes in one column
        private const float GapPart = 120f;  // space between parts (bands)
        private const float Grid = 10f;      // snap positions to this grid

        // True if the last arrange had to move the whole block to a free spot.
        public static bool LastShifted { get; private set; }

        // ---------- F12 / Shift+F12: arrange the traced chain ----------
        // maxDepth: 1 = only direct neighbours, 0 = the whole chain
        public static int ArrangeChain(GH_Canvas canvas, int maxDepth)
        {
            var doc = canvas?.Document;
            if (doc == null) return 0;

            var r = TraceEngine.Trace(doc, maxDepth, TraceEngine.Direction);
            if (r.IsEmpty) return 0;

            var objects = new Dictionary<Guid, IGH_DocumentObject>();
            foreach (var id in r.Selected.Concat(r.Upstream).Concat(r.Downstream))
            {
                if (objects.ContainsKey(id)) continue;
                var obj = doc.FindObject(id, true);
                if (obj?.Attributes != null) objects[id] = obj;
            }
            if (objects.Count == 0) return 0;

            var edges = new List<(Guid from, Guid to)>();
            foreach (var w in r.Wires)
                AddEdge(edges, objects, Owner(w.From), Owner(w.To));

            var anchor = r.Selected.FirstOrDefault(objects.ContainsKey);
            Layout(canvas, doc, objects, edges, anchor, "Arrange chain", keepSelected: r.Selected);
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

            var edges = new List<(Guid from, Guid to)>();
            foreach (var obj in objects.Values)
                foreach (var p in InputParams(obj))
                    foreach (var src in p.Sources)
                        AddEdge(edges, objects, Owner(src), obj.InstanceGuid);

            Layout(canvas, doc, objects, edges, Guid.Empty, "Arrange selection", keepSelected: objects.Keys);
            return objects.Count;
        }

        // ---------- shared layout ----------
        // anchor: this object stays where it is (if it doesn't collide). Empty = the block
        // starts at the current top-left corner of the objects.
        private static void Layout(GH_Canvas canvas, GH_Document doc,
            Dictionary<Guid, IGH_DocumentObject> objects, List<(Guid from, Guid to)> edges,
            Guid anchor, string undoName, IEnumerable<Guid> keepSelected)
        {
            var bounds = objects.ToDictionary(o => o.Key, o => o.Value.Attributes.Bounds);
            var preds = objects.Keys.ToDictionary(k => k, k => new List<Guid>());
            var succs = objects.Keys.ToDictionary(k => k, k => new List<Guid>());
            foreach (var (from, to) in edges)
            {
                if (!succs[from].Contains(to)) succs[from].Add(to);
                if (!preds[to].Contains(from)) preds[to].Add(from);
            }

            // 1. Split into parts (islands of wired-together objects), ordered by their current height.
            var parts = Parts(objects.Keys, preds, succs)
                .OrderBy(p => p.Average(id => CenterY(bounds[id])))
                .ToList();

            // 2. Lay out each part on its own (local coordinates, top-left at 0,0) and stack them.
            var target = new Dictionary<Guid, RectangleF>();
            float top = 0f;
            foreach (var part in parts)
            {
                var local = LayoutPart(part, bounds, preds, succs);
                var box = Union(local.Values);
                foreach (var pair in local)
                {
                    var t = pair.Value;
                    target[pair.Key] = new RectangleF(t.X - box.Left, t.Y - box.Top + top, t.Width, t.Height);
                }
                top += box.Height + GapPart;
            }

            // 3. Put the block on the canvas: the anchor stays put, or start at the current top-left.
            PointF move;
            if (anchor != Guid.Empty && target.ContainsKey(anchor))
                move = new PointF(bounds[anchor].Left - target[anchor].Left, bounds[anchor].Top - target[anchor].Top);
            else
            {
                var now = Union(bounds.Values);
                move = new PointF(now.Left, now.Top);
            }
            move = new PointF(Snap(move.X), Snap(move.Y));
            foreach (var id in target.Keys.ToList())
            {
                var t = target[id];
                target[id] = new RectangleF(t.X + move.X, t.Y + move.Y, t.Width, t.Height);
            }

            // 4. Would the new layout land on top of components that are not being arranged?
            //    Then move the whole block (anchor included) to the nearest free spot.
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

            try
            {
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
            }
            catch (Exception ex)
            {
                canvas.Refresh();
                // The undo record is already there, so Ctrl+Z puts every box back.
                throw new InvalidOperationException(ex.Message + "; some boxes may have moved, press Ctrl+Z to put them back", ex);
            }

            // Keep the same selection as before, so pressing another arrange key next starts
            // from the same component (F9 selects the whole chain if you want to drag it).
            var keep = new HashSet<Guid>(keepSelected);
            foreach (var obj in doc.Objects)
                if (obj.Attributes != null)
                    obj.Attributes.Selected = keep.Contains(obj.InstanceGuid);

            TraceEngine.Invalidate();
            canvas.Refresh();

            // If the block went somewhere else and is now (partly) off screen, slide the view
            // there without changing the zoom.
            if (LastShifted)
            {
                try
                {
                    var box = Union(objects.Values.Select(o => o.Attributes.Bounds));
                    var seen = canvas.Viewport.VisibleRegion;
                    if (!seen.Contains(box))
                    {
                        var view = new RectangleF(
                            box.Left + box.Width / 2f - seen.Width / 2f,
                            box.Top + box.Height / 2f - seen.Height / 2f,
                            seen.Width, seen.Height);
                        new GH_NamedView(canvas.Viewport.ScreenPort, view).SetToViewport(canvas, 300);
                    }
                }
                catch (Exception) { /* moving the view is only a nicety */ }
            }
        }

        // Lays out one part. Returns where each box goes (any origin; the caller moves it).
        private static Dictionary<Guid, RectangleF> LayoutPart(List<Guid> part,
            Dictionary<Guid, RectangleF> bounds, Dictionary<Guid, List<Guid>> preds, Dictionary<Guid, List<Guid>> succs)
        {
            // Column = longest chain of inputs before it (inputs with nothing before them = column 0).
            // Grasshopper doesn't allow loops, but stop after N rounds just in case.
            var column = part.ToDictionary(k => k, k => 0);
            for (int round = 0; round < part.Count; round++)
            {
                bool changed = false;
                foreach (var id in part)
                    foreach (var p in preds[id])
                        if (column[p] + 1 > column[id]) { column[id] = column[p] + 1; changed = true; }
                if (!changed) break;
            }

            // Order inside each column: start from today's height on the canvas, then nudge each box
            // towards the average rank of its neighbours (a few passes) so wires cross less.
            var columns = part.GroupBy(id => column[id])
                .ToDictionary(g => g.Key, g => g.OrderBy(id => CenterY(bounds[id])).ToList());
            var keys = columns.Keys.OrderBy(k => k).ToList();

            var rank = new Dictionary<Guid, float>();
            foreach (var c in columns.Values) for (int i = 0; i < c.Count; i++) rank[c[i]] = i;

            for (int pass = 0; pass < 4; pass++)
            {
                var order = pass % 2 == 0 ? keys : Enumerable.Reverse(keys).ToList();
                foreach (var k in order)
                {
                    var list = columns[k];
                    var score = list.ToDictionary(id => id, id =>
                    {
                        var near = preds[id].Concat(succs[id]).Where(n => column[n] != k).ToList();
                        return near.Count == 0 ? rank[id] : near.Average(n => rank[n]);
                    });
                    columns[k] = list.OrderBy(id => score[id]).ThenBy(id => rank[id]).ToList();
                    for (int i = 0; i < columns[k].Count; i++) rank[columns[k][i]] = i;
                }
            }

            // Column x positions (every column is as wide as its widest box)
            var left = new Dictionary<int, float>();
            float x = 0f;
            foreach (var k in keys)
            {
                left[k] = Snap(x);
                x += columns[k].Max(id => bounds[id].Width) + GapX;
            }

            // Heights: follow the inputs, left to right; then line up input-less boxes with what they feed.
            var centre = new Dictionary<Guid, float>();
            PlaceColumns(keys, columns, bounds, centre, id => preds[id]);
            foreach (var k in Enumerable.Reverse(keys))
            {
                var list = columns[k];
                if (list.Any(id => preds[id].Count > 0)) continue; // only columns made of pure inputs
                PlaceColumn(list, bounds, centre, id => succs[id]);
            }
            // The inputs moved, so let the rest follow them once more.
            PlaceColumns(keys.Where(k => columns[k].Any(id => preds[id].Count > 0)).ToList(), columns, bounds, centre, id => preds[id]);

            var result = new Dictionary<Guid, RectangleF>();
            foreach (var id in part)
            {
                var b = bounds[id];
                result[id] = new RectangleF(left[column[id]], Snap(centre[id] - b.Height / 2f), b.Width, b.Height);
            }
            return result;
        }

        private static void PlaceColumns(List<int> keys, Dictionary<int, List<Guid>> columns,
            Dictionary<Guid, RectangleF> bounds, Dictionary<Guid, float> centre, Func<Guid, List<Guid>> follow)
        {
            foreach (var k in keys) PlaceColumn(columns[k], bounds, centre, follow);
        }

        // Places one column top to bottom: each box wants to sit at the average height of the
        // already-placed boxes it follows; the column is sorted by that wish and boxes never overlap.
        private static void PlaceColumn(List<Guid> list, Dictionary<Guid, RectangleF> bounds,
            Dictionary<Guid, float> centre, Func<Guid, List<Guid>> follow)
        {
            var wish = new Dictionary<Guid, float?>();
            foreach (var id in list)
            {
                var placed = follow(id).Where(centre.ContainsKey).ToList();
                wish[id] = placed.Count > 0 ? placed.Average(n => centre[n]) : (float?)null;
            }

            // Boxes without a wish keep their place in the order, right after the box before them.
            var order = new List<Guid>();
            float last = float.NegativeInfinity;
            var keyed = new List<(Guid id, float key, int i)>();
            for (int i = 0; i < list.Count; i++)
            {
                var w = wish[list[i]];
                if (w.HasValue) last = w.Value;
                keyed.Add((list[i], w ?? last, i));
            }
            order = keyed.OrderBy(t => t.key).ThenBy(t => t.i).Select(t => t.id).ToList();
            list.Clear();
            list.AddRange(order);

            float bottom = float.NegativeInfinity;
            foreach (var id in list)
            {
                float h = bounds[id].Height;
                float want = wish[id].HasValue
                    ? wish[id].Value - h / 2f
                    : (float.IsNegativeInfinity(bottom) ? 0f : bottom + GapY);
                float y = float.IsNegativeInfinity(bottom) ? want : Math.Max(want, bottom + GapY);
                y = Snap(y);
                if (!float.IsNegativeInfinity(bottom) && y < bottom + GapY) y += Grid; // snapping must not overlap
                centre[id] = y + h / 2f;
                bottom = y + h;
            }
        }

        // Groups objects that are wired together (ignoring wire direction).
        private static List<List<Guid>> Parts(IEnumerable<Guid> ids,
            Dictionary<Guid, List<Guid>> preds, Dictionary<Guid, List<Guid>> succs)
        {
            var parts = new List<List<Guid>>();
            var seen = new HashSet<Guid>();
            foreach (var start in ids)
            {
                if (!seen.Add(start)) continue;
                var part = new List<Guid>();
                var stack = new Stack<Guid>();
                stack.Push(start);
                while (stack.Count > 0)
                {
                    var id = stack.Pop();
                    part.Add(id);
                    foreach (var n in preds[id].Concat(succs[id]))
                        if (seen.Add(n)) stack.Push(n);
                }
                parts.Add(part);
            }
            return parts;
        }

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

            if (others.Count == 0 || Fits(0, 0)) return PointF.Empty;
            for (float d = Step; d <= Reach; d += Step)   // down, up, further down, further up...
            {
                if (Fits(0, d)) return new PointF(0, d);
                if (Fits(0, -d)) return new PointF(0, -d);
            }
            for (float d = Step; d <= Reach; d += Step)   // then to the right
                if (Fits(d, 0)) return new PointF(d, 0);

            // Nothing free nearby: just below everything else on the canvas.
            var all = Union(others);
            return new PointF(0, Snap(all.Bottom + 100f - blockBox.Top));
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

        private static void AddEdge(List<(Guid, Guid)> edges, Dictionary<Guid, IGH_DocumentObject> objects, Guid? from, Guid? to)
        {
            if (from == null || to == null || from == to) return;
            if (!objects.ContainsKey(from.Value) || !objects.ContainsKey(to.Value)) return;
            edges.Add((from.Value, to.Value));
        }

        private static float Snap(float v) => (float)Math.Round(v / Grid) * Grid;

        private static float CenterY(RectangleF b) => b.Top + b.Height / 2f;

        private static RectangleF Union(IEnumerable<RectangleF> boxes)
        {
            RectangleF? box = null;
            foreach (var b in boxes) box = box.HasValue ? RectangleF.Union(box.Value, b) : b;
            return box ?? RectangleF.Empty;
        }
    }
}
