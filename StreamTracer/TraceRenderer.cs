using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;

namespace StreamTracer
{
    // Draws the highlight on top of the normal Grasshopper canvas.
    // Paint order: background -> groups -> wires -> objects.
    public sealed class TraceRenderer
    {
        public bool Enabled = true;

        private TraceResult _current = new TraceResult();

        // B2-B3: Visual settings.
        private static readonly Color UpColor = Color.FromArgb(0, 91, 120);
        private static readonly Color DownColor = Color.FromArgb(66, 22, 94);
        private static readonly Color SelectedColor = Color.FromArgb(198, 255, 52);
        private static readonly Color GlowColor = Color.FromArgb(198, 255, 52);

        private const int FadeAlpha = 179;
        private const float WireWidth = 5f;
        private const float OutlineWidth = 2.5f;
        private const float CornerRadius = 5f;

        private static bool DarkCanvas =>
            GH_Skin.canvas_back.GetBrightness() < 0.4f;

        // B4: Counter label settings.
        private static readonly Color CounterBackground =
            Color.FromArgb(245, 23, 20, 23);

        private static readonly Color CounterUpColor =
            Color.FromArgb(56, 158, 192);

        private static readonly Color CounterDownColor =
            Color.FromArgb(183, 130, 223);

        private const float CounterFontSize = 12f;
        private const float CounterHeight = 30f;
        private const float CounterGap = 12f;
        private const float CounterRadius = 6f;

        // Mac safety: once a drawing step fails, stop calling it so the canvas keeps working.
        private bool _wiresFailed, _objectsFailed, _noticeFailed, _counterFailed;

        private static void Safe(System.Action draw, ref bool failed)
        {
            if (failed) return;
            try { draw(); }
            catch (System.Exception ex)
            {
                failed = true;
                Rhino.RhinoApp.WriteLine("Stream Tracer: a drawing step failed and was turned off (" + ex.Message + ")");
            }
        }

        // "Segoe UI" only exists on Windows; fall back to the system sans-serif font elsewhere.
        private static Font LabelFont(float size)
        {
            var family = System.Array.Exists(FontFamily.Families, f => f.Name == "Segoe UI")
                ? new FontFamily("Segoe UI")
                : FontFamily.GenericSansSerif;
            return new Font(family, size, FontStyle.Bold, GraphicsUnit.Pixel);
        }

        // B5: Transient toggle notification.
        private bool _showToggleNotice;
        private const int NoticeDuration = 2000;

        public void Attach(GH_Canvas canvas)
        {
            // Each handler is wrapped in Safe(...): if drawing fails (e.g. a GDI+ feature
            // missing on Rhino for Mac), that part is skipped instead of breaking the canvas.
            canvas.CanvasPostPaintWires += c => Safe(() => OnPostPaintWires(c), ref _wiresFailed);
            canvas.CanvasPostPaintObjects += c => Safe(() => OnPostPaintObjects(c), ref _objectsFailed);
            // Separate handler so OFF and empty selections also show feedback.
            canvas.CanvasPostPaintObjects += c => Safe(() => DrawToggleNotice(c), ref _noticeFailed);

            var noticeTimer = new Timer { Interval = NoticeDuration };
            noticeTimer.Tick += (s, e) =>
            {
                noticeTimer.Stop();
                _showToggleNotice = false;
                canvas.Invalidate();
            };
            canvas.Disposed += (s, e) => noticeTimer.Dispose();

            // F8 toggles the tracer on/off.
            canvas.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.F8) return;
                Enabled = !Enabled;
                _showToggleNotice = true;
                noticeTimer.Stop();
                noticeTimer.Start();
                canvas.Refresh();
            };
        }

        // Step 1: Fade unrelated wires and redraw the traced chain.
        private void OnPostPaintWires(GH_Canvas sender)
        {
            _current = Enabled
                ? TraceEngine.Trace(sender.Document)
                : new TraceResult();

            if (_current.IsEmpty) return;

            var g = sender.Graphics;

            using (var fade = new SolidBrush(
                Color.FromArgb(FadeAlpha, GH_Skin.canvas_back)))
            {
                g.FillRectangle(fade, sender.Viewport.VisibleRegion);
            }

            using (var upPen = new Pen(UpColor, WireWidth))
            using (var downPen = new Pen(DownColor, WireWidth))
            using (var contrastPen = new Pen(
                Color.FromArgb(185, 185, 185), WireWidth + 2f))
            {
                foreach (var w in _current.Wires)
                {
                    if (w.From.Attributes == null ||
                        w.To.Attributes == null) continue;

                    var path = GH_Painter.ConnectionPath(
                        w.From.Attributes.OutputGrip,
                        w.To.Attributes.InputGrip,
                        GH_WireDirection.right,
                        GH_WireDirection.left);

                    if (path == null) continue;

                    using (path)
                    {
                        if (DarkCanvas && w.IsUpstream)
                            g.DrawPath(contrastPen, path);

                        g.DrawPath(
                            w.IsUpstream ? upPen : downPen, path);
                    }
                }
            }
        }

        // Step 2: Fade unrelated objects and outline the traced chain.
        private void OnPostPaintObjects(GH_Canvas sender)
        {
            if (_current.IsEmpty) return;

            var doc = sender.Document;
            if (doc == null) return;

            var g = sender.Graphics;
            RectangleF? labelAnchor = null;

            using (var fade = new SolidBrush(
                Color.FromArgb(FadeAlpha, GH_Skin.canvas_back)))
            using (var upPen = new Pen(UpColor, OutlineWidth))
            using (var downPen = new Pen(DownColor, OutlineWidth))
            using (var selectedPen = new Pen(SelectedColor, 3f))
            using (var contrastPen = new Pen(
                Color.FromArgb(185, 185, 185), OutlineWidth + 2f))
            using (var glowOuter = new Pen(
                Color.FromArgb(35, GlowColor), 12f))
            using (var glowInner = new Pen(
                Color.FromArgb(85, GlowColor), 7f))
            {
                foreach (var obj in doc.Objects)
                {
                    if (obj is GH_Group) continue;
                    if (obj.Attributes == null) continue;

                    var id = obj.InstanceGuid;
                    var rect = obj.Attributes.Bounds;

                    if (_current.Selected.Contains(id))
                    {
                        if (labelAnchor == null)
                            labelAnchor = rect;

                        Outline(g, rect, glowOuter);
                        Outline(g, rect, glowInner);
                        Outline(g, rect, selectedPen);
                        continue;
                    }

                    if (_current.Upstream.Contains(id))
                    {
                        if (DarkCanvas)
                            Outline(g, rect, contrastPen);

                        Outline(g, rect, upPen);
                    }
                    else if (_current.Downstream.Contains(id))
                    {
                        Outline(g, rect, downPen);
                    }
                    else
                    {
                        g.FillRectangle(fade, rect);
                    }
                }
            }

            if (labelAnchor.HasValue)
            {
                var anchor = labelAnchor.Value;
                Safe(() => DrawCounter(g, anchor, sender.ClientRectangle, sender.Viewport), ref _counterFailed);
            }
        }

        // B3: Rounded component outlines.
        private static void Outline(
            Graphics g, RectangleF r, Pen pen)
        {
            r.Inflate(3f, 3f);

            float d = System.Math.Min(
                CornerRadius * 2f,
                System.Math.Min(r.Width, r.Height));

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

        // B4: Zoom-independent upstream/downstream counter.
        private void DrawCounter(
            Graphics g, RectangleF anchor, Rectangle viewport, GH_Viewport view)
        {
            var state = g.Save();

            try
            {
                // Include the selection outline and glow.
                anchor.Inflate(9f, 9f);

                // Convert Grasshopper canvas coordinates to screen pixels.
                var points = new PointF[]
                {
                    new PointF(anchor.Left, anchor.Top),
                    new PointF(anchor.Right, anchor.Bottom)
                };

                points[0] = view.ProjectPoint(points[0]);
                points[1] = view.ProjectPoint(points[1]);

                float left = System.Math.Min(points[0].X, points[1].X);
                float right = System.Math.Max(points[0].X, points[1].X);
                float top = System.Math.Min(points[0].Y, points[1].Y);
                float bottom = System.Math.Max(points[0].Y, points[1].Y);

                // Keep the label readable at every zoom level.
                g.ResetTransform();
                g.PageUnit = GraphicsUnit.Pixel;
                g.PageScale = 1f;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                g.TextRenderingHint =
                    System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

                string up = $"{_current.Upstream.Count} UP";
                string down = $"{_current.Downstream.Count} DOWN";

                using (var font = LabelFont(CounterFontSize))
                using (var bg = new SolidBrush(CounterBackground))
                using (var upBrush = new SolidBrush(CounterUpColor))
                using (var downBrush = new SolidBrush(CounterDownColor))
                using (var divider = new Pen(
                    Color.FromArgb(90, 90, 90), 1f))
                {
                    float upWidth = g.MeasureString(up, font).Width;
                    float downWidth = g.MeasureString(down, font).Width;

                    float width = upWidth + downWidth + 64f;
                    float height = CounterHeight;

                    // Centre the counter below the selected component.
                    float x = (left + right - width) / 2f;
                    float y = bottom + CounterGap;

                    const float margin = 6f;

                    // Avoid drawing outside the horizontal canvas edges.
                    if (width > viewport.Width - margin * 2f)
                        return;

                    x = System.Math.Max(
                        viewport.Left + margin,
                        System.Math.Min(
                            x, viewport.Right - width - margin));

                    // If there is no space below, place it above.
                    if (y + height > viewport.Bottom - margin)
                        y = top - height - CounterGap;

                    // Avoid covering the selected component or
                    // drawing a partially clipped label.
                    if (y < viewport.Top + margin ||
                        y + height > viewport.Bottom - margin)
                        return;

                    var box = new RectangleF(x, y, width, height);

                    // Draw rounded dark background.
                    using (var path = new GraphicsPath())
                    {
                        float d = CounterRadius * 2f;

                        path.AddArc(
                            box.Left, box.Top, d, d, 180, 90);

                        path.AddArc(
                            box.Right - d, box.Top, d, d, 270, 90);

                        path.AddArc(
                            box.Right - d, box.Bottom - d,
                            d, d, 0, 90);

                        path.AddArc(
                            box.Left, box.Bottom - d,
                            d, d, 90, 90);

                        path.CloseFigure();

                        g.FillPath(bg, path);
                    }

                    // Font.GetHeight(Graphics) is missing in Rhino for Mac; MeasureString works everywhere.
                    float textY =
                        y + (height - g.MeasureString(up, font).Height) / 2f;

                    float dotY = y + (height - 8f) / 2f;

                    // Upstream indicator and count.
                    g.FillEllipse(
                        upBrush, x + 10f, dotY, 8f, 8f);

                    g.DrawString(
                        up, font, Brushes.White, x + 24f, textY);

                    // Vertical divider.
                    float split = x + upWidth + 30f;

                    g.DrawLine(
                        divider,
                        split, y + 6f,
                        split, y + height - 6f);

                    // Downstream indicator and count.
                    g.FillEllipse(
                        downBrush, split + 10f, dotY, 8f, 8f);

                    g.DrawString(
                        down, font, Brushes.White,
                        split + 24f, textY);
                }
            }
            finally
            {
                // Restore the original Grasshopper canvas graphics.
                g.Restore(state);
            }
        }

        // B5: Draw in screen pixels, independent of canvas zoom.
        private void DrawToggleNotice(GH_Canvas sender)
        {
            if (!_showToggleNotice) return;
            var g = sender.Graphics;
            var state = g.Save();
            try
            {
                g.ResetTransform();
                g.PageUnit = GraphicsUnit.Pixel;
                g.PageScale = 1f;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                var viewport = sender.ClientRectangle;
                const float width = 215f, height = 42f, margin = 12f;
                if (viewport.Width < width + 2 * margin ||
                    viewport.Height < height + 2 * margin) return;
                float x = viewport.Right - width - margin;
                float y = viewport.Bottom - height - margin;
                var accent = Enabled ? SelectedColor : Color.FromArgb(170, 170, 170);
                using (var bg = new SolidBrush(CounterBackground))
                using (var indicator = new SolidBrush(accent))
                using (var font = LabelFont(12f))
                using (var path = new GraphicsPath())
                {
                    const float d = 16f;
                    path.AddArc(x, y, d, d, 180, 90);
                    path.AddArc(x + width - d, y, d, d, 270, 90);
                    path.AddArc(x + width - d, y + height - d, d, d, 0, 90);
                    path.AddArc(x, y + height - d, d, d, 90, 90);
                    path.CloseFigure();
                    g.FillPath(bg, path);
                    g.FillEllipse(indicator, x + 12f, y + 16f, 10f, 10f);
                    float textY = y + (height - g.MeasureString("STREAM TRACER", font).Height) / 2f; // Mac-safe
                    g.DrawString("STREAM TRACER", font, Brushes.White, x + 30f, textY);
                    string status = Enabled ? "ON" : "OFF";
                    float statusWidth = g.MeasureString(status, font).Width;
                    g.DrawString(status, font, indicator, x + width - 12f - statusWidth, textY);
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

    }
}
