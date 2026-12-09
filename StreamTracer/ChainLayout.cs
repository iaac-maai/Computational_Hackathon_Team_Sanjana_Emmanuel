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
    // F12: tidies up the traced chain into columns by depth.
    // Upstream goes to the left (ring 1 next to the selection, ring 2 further left...),
    // downstream goes to the right. The selected component stays where it is.
    // The move is one undo step, so Ctrl+Z puts everything back.
    public static class ChainLayout
    {
        private const float GapX = 80f;   // space between columns
        private const float GapY = 24f;   // space between boxes in one column

        public static int ArrangeChain(GH_Canvas canvas)
        {
            var doc = canvas?.Document;
            if (doc == null) return 0;

            var r = TraceEngine.Trace(doc);
            if (r.IsEmpty) return 0;

            // 1. Put every object of the chain in a column (its "ring").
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

            // Neighbours inside the chain (used to order each column so wires cross less)
            var neighbours = objects.Keys.ToDictionary(k => k, k => new List<Guid>());
            foreach (var w in r.Wires)
            {
                var a = w.From?.Attributes?.GetTopLevel?.DocObject?.InstanceGuid;
                var b = w.To?.Attributes?.GetTopLevel?.DocObject?.InstanceGuid;
                if (a == null || b == null || a == b) continue;
                if (!neighbours.ContainsKey(a.Value) || !neighbours.ContainsKey(b.Value)) continue;
                neighbours[a.Value].Add(b.Value);
                neighbours[b.Value].Add(a.Value);
            }

            // 2. Order inside each column: start from today's height on the canvas,
            //    then nudge each box towards the average height of its neighbours (a few passes).
            var columns = objects.Keys
                .GroupBy(id => column[id])
                .ToDictionary(g => g.Key, g => g.OrderBy(id => CenterY(objects[id])).ToList());
            var keys = columns.Keys.OrderBy(k => k).ToList();

            var rank = new Dictionary<Guid, float>();
            void Rank() { foreach (var c in columns.Values) for (int i = 0; i < c.Count; i++) rank[c[i]] = i; }
            Rank();

            for (int pass = 0; pass < 4; pass++)
            {
                var order = pass % 2 == 0 ? keys : Enumerable.Reverse(keys).ToList();
                foreach (var k in order)
                {
                    if (k == 0) continue; // keep the selection's own order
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

            // 3. Work out where each column goes. The selection is the anchor.
            var widths = columns.ToDictionary(c => c.Key, c => c.Value.Max(id => objects[id].Attributes.Bounds.Width));
            var anchorBox = columns.ContainsKey(0)
                ? Union(columns[0].Select(id => objects[id].Attributes.Bounds))
                : objects.Values.First().Attributes.Bounds;
            float centerY = anchorBox.Top + anchorBox.Height / 2f;

            var columnLeft = new Dictionary<int, float>();
            columnLeft[0] = anchorBox.Left;
            if (!widths.ContainsKey(0)) widths[0] = anchorBox.Width;
            for (int k = 1; k <= keys.Last(); k++)
                columnLeft[k] = columnLeft[k - 1] + Width(widths, k - 1) + GapX;
            for (int k = -1; k >= keys.First(); k--)
                columnLeft[k] = columnLeft[k + 1] - GapX - Width(widths, k);

            // 4. One undo record for the whole move, then move every box.
            var record = new GH_UndoRecord("Arrange chain");
            foreach (var obj in objects.Values)
                record.AddAction(new GH_PivotAction(obj));
            doc.UndoServer.PushUndoRecord(record);

            foreach (var k in keys)
            {
                var list = columns[k];
                float total = list.Sum(id => objects[id].Attributes.Bounds.Height) + GapY * (list.Count - 1);
                float y = centerY - total / 2f;

                foreach (var id in list)
                {
                    var att = objects[id].Attributes;
                    var b = att.Bounds;
                    // Upstream columns line up on their right edge, downstream on their left edge,
                    // so the wires between columns are short and even.
                    float x = k < 0 ? columnLeft[k] + widths[k] - b.Width : columnLeft[k];
                    if (k != 0)
                    {
                        att.Pivot = new PointF(att.Pivot.X + (x - b.Left), att.Pivot.Y + (y - b.Top));
                        att.ExpireLayout();
                        att.PerformLayout();
                    }
                    y += b.Height + GapY;
                }
            }

            // Select the arranged chain so it can be dragged somewhere else in one go.
            foreach (var obj in doc.Objects)
                if (obj.Attributes != null)
                    obj.Attributes.Selected = objects.ContainsKey(obj.InstanceGuid);

            TraceEngine.Invalidate();
            canvas.Refresh();
            return objects.Count;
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
