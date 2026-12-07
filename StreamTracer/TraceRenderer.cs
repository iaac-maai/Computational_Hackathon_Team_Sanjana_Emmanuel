using System.Drawing;
using System.Drawing.Drawing2D;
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

        // Visual settings: change these values to update the palette.
        private static readonly Color UpColor = Color.FromArgb(0, 91, 120);
        private static readonly Color DownColor = Color.FromArgb(66, 22, 94);
        private static readonly Color SelectedColor = Color.FromArgb(198, 255, 52);
        private static readonly Color GlowColor = Color.FromArgb(198, 255, 52);
        private const int FadeAlpha = 179;
        private const float WireWidth = 5f;
        private const float OutlineWidth = 2.5f;
        private const float CornerRadius = 5f;
        private static bool DarkCanvas => GH_Skin.canvas_back.GetBrightness() < 0.4f;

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

            using (var upPen = new Pen(UpColor, WireWidth))
            using (var downPen = new Pen(DownColor, WireWidth))
            using (var contrastPen = new Pen(Color.FromArgb(185, 185, 185), WireWidth + 2f))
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

                    using (path)
                    {
                        if (DarkCanvas && w.IsUpstream) g.DrawPath(contrastPen, path);
                        g.DrawPath(w.IsUpstream ? upPen : downPen, path);
                    }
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
            using (var upPen = new Pen(UpColor, OutlineWidth))
            using (var downPen = new Pen(DownColor, OutlineWidth))
            using (var selectedPen = new Pen(SelectedColor, 3f))
            using (var contrastPen = new Pen(Color.FromArgb(185, 185, 185), OutlineWidth + 2f))
            using (var glowOuter = new Pen(Color.FromArgb(35, GlowColor), 12f))
            using (var glowInner = new Pen(Color.FromArgb(85, GlowColor), 7f))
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
                        Outline(g, rect, glowOuter);
                        Outline(g, rect, glowInner);
                        Outline(g, rect, selectedPen);
                        continue;
                    }

                    if (_current.Upstream.Contains(id))
                    {
                        if (DarkCanvas) Outline(g, rect, contrastPen);
                        Outline(g, rect, upPen);
                    }
                    else if (_current.Downstream.Contains(id)) Outline(g, rect, downPen);
                    else g.FillRectangle(fade, rect);
                }
            }

            if (labelAnchor.HasValue) DrawCounter(g, labelAnchor.Value);
        }

        private static void Outline(Graphics g, RectangleF r, Pen pen)
        {
            r.Inflate(3f, 3f);
            float d = System.Math.Min(CornerRadius * 2f, System.Math.Min(r.Width, r.Height));
            if (d <= 0f) return;
            using (var path = new GraphicsPath())
            {
                path.AddArc(r.Left, r.Top, d, d, 180, 90);
                path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                g.DrawPath(pen, path);
            }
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
