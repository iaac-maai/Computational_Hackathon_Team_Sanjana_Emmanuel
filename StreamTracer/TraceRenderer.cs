using System.Drawing;
using System.Windows.Forms;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;

namespace StreamTracer
{
    // Draws the highlight on top of the normal Grasshopper canvas.
    // Paint order in Grasshopper: background -> groups -> wires -> objects.
    public sealed class TraceRenderer
    {
        public bool Enabled = true;

        private TraceResult _current = new TraceResult();

        private static readonly Color UpColor = Color.FromArgb(0, 140, 255);   // blue
        private static readonly Color DownColor = Color.FromArgb(255, 140, 0); // orange
        private const int FadeAlpha = 170;                                      // 0 = no fade, 255 = invisible

        public void Attach(GH_Canvas canvas)
        {
            canvas.CanvasPostPaintWires += OnPostPaintWires;
            canvas.CanvasPostPaintObjects += OnPostPaintObjects;

            // F8 toggles the tracer on/off
            canvas.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.F8) return;
                Enabled = !Enabled;
                canvas.Refresh();
            };
        }

        // Step 1: after wires are drawn, fade groups + all wires, then redraw the chain's wires in colour.
        private void OnPostPaintWires(GH_Canvas sender)
        {
            // Recomputed on every paint: simple, always correct, and fast enough for big files.
            _current = Enabled ? TraceEngine.Trace(sender.Document) : new TraceResult();
            if (_current.IsEmpty) return;

            var g = sender.Graphics;

            using (var fade = new SolidBrush(Color.FromArgb(FadeAlpha, GH_Skin.canvas_back)))
                g.FillRectangle(fade, sender.Viewport.VisibleRegion);

            using (var upPen = new Pen(UpColor, 3f))
            using (var downPen = new Pen(DownColor, 3f))
            {
                foreach (var w in _current.Wires)
                {
                    if (w.From.Attributes == null || w.To.Attributes == null) continue;

                    var path = GH_Painter.ConnectionPath(
                        w.From.Attributes.OutputGrip,
                        w.To.Attributes.InputGrip,
                        GH_WireDirection.right,
                        GH_WireDirection.left);
                    if (path == null) continue;

                    g.DrawPath(w.IsUpstream ? upPen : downPen, path);
                    path.Dispose();
                }
            }
        }

        // Step 2: after objects are drawn, fade unrelated ones and outline the chain.
        private void OnPostPaintObjects(GH_Canvas sender)
        {
            if (_current.IsEmpty) return;
            var doc = sender.Document;
            if (doc == null) return;

            var g = sender.Graphics;
            RectangleF? labelAnchor = null;

            using (var fade = new SolidBrush(Color.FromArgb(FadeAlpha, GH_Skin.canvas_back)))
            using (var upPen = new Pen(UpColor, 2.5f))
            using (var downPen = new Pen(DownColor, 2.5f))
            {
                foreach (var obj in doc.Objects)
                {
                    if (obj is GH_Group) continue; // groups were already faded with the wires
                    if (obj.Attributes == null) continue;

                    var id = obj.InstanceGuid;
                    var rect = obj.Attributes.Bounds;

                    if (_current.Selected.Contains(id))
                    {
                        if (labelAnchor == null) labelAnchor = rect;
                        continue; // Grasshopper already highlights the selection
                    }

                    if (_current.Upstream.Contains(id)) Outline(g, rect, upPen);
                    else if (_current.Downstream.Contains(id)) Outline(g, rect, downPen);
                    else g.FillRectangle(fade, rect);
                }
            }

            if (labelAnchor.HasValue) DrawCounter(g, labelAnchor.Value);
        }

        private static void Outline(Graphics g, RectangleF r, Pen pen)
        {
            g.DrawRectangle(pen, r.X - 3, r.Y - 3, r.Width + 6, r.Height + 6);
        }

        private void DrawCounter(Graphics g, RectangleF anchor)
        {
            var text = $"▲ {_current.Upstream.Count} upstream   ▼ {_current.Downstream.Count} downstream";
            using (var font = new Font("Arial", 7f, FontStyle.Bold))
            {
                var size = g.MeasureString(text, font);
                var box = new RectangleF(anchor.X, anchor.Y - size.Height - 10, size.Width + 8, size.Height + 4);

                using (var bg = new SolidBrush(Color.FromArgb(230, 40, 40, 40)))
                    g.FillRectangle(bg, box);
                g.DrawString(text, font, Brushes.White, box.X + 4, box.Y + 2);
            }
        }
    }
}
