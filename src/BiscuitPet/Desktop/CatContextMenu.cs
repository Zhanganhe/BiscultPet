using System.Drawing.Drawing2D;

namespace BiscuitPet.Desktop;

public sealed class CatContextMenu : ContextMenuStrip
{
    private static readonly Color MenuBackground = Color.FromArgb(255, 250, 246);
    private static readonly Color MenuBorder = Color.FromArgb(232, 183, 163);
    private static readonly Color MenuAccent = Color.FromArgb(190, 113, 91);
    private static readonly Color MenuText = Color.FromArgb(91, 70, 59);
    private static readonly Color MenuSelected = Color.FromArgb(255, 224, 209);

    public CatContextMenu()
    {
        Renderer = new CatMenuRenderer();
        Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Regular, GraphicsUnit.Point);
        ForeColor = MenuText;
        BackColor = MenuBackground;
        Padding = new Padding(8, 8, 8, 8);
        ShowImageMargin = false;
        ShowCheckMargin = true;
        Items.Add(new HeaderSpacer());
        DropShadowEnabled = false;
        Opened += (_, _) => UpdateRegion();
        SizeChanged += (_, _) => UpdateRegion();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Font.Dispose();
        }

        base.Dispose(disposing);
    }

    private void UpdateRegion()
    {
        if (!IsHandleCreated || Width <= 0 || Height <= 0)
        {
            return;
        }

        using var path = CreateRoundedRectangle(ClientRectangle, 16);
        using var region = new Region(path);
        Region = region;
        Invalidate();
    }

    private static GraphicsPath CreateRoundedRectangle(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        var diameter = radius * 2;
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter - 1, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter - 1, bounds.Bottom - diameter - 1, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter - 1, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    internal sealed class CompactMenuItem : ToolStripMenuItem
    {
        public CompactMenuItem(string text) : base(text)
        {
        }

        public override Size GetPreferredSize(Size constrainingSize)
        {
            var size = base.GetPreferredSize(constrainingSize);
            size.Height = 20;
            return size;
        }
    }

    internal sealed class CompactSeparator : ToolStripSeparator
    {
        public override Size GetPreferredSize(Size constrainingSize)
        {
            var size = base.GetPreferredSize(constrainingSize);
            size.Height = 5;
            return size;
        }
    }

    private sealed class HeaderSpacer : ToolStripItem
    {
        public HeaderSpacer()
        {
            Height = 50;
            Margin = Padding.Empty;
            Overflow = ToolStripItemOverflow.Never;
        }

        public override Size GetPreferredSize(Size constrainingSize) => new(118, 50);
    }

    private sealed class CatMenuRenderer : ToolStripRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            var graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var backgroundPath = CreateRoundedRectangle(e.ToolStrip.ClientRectangle, 16);
            using var backgroundBrush = new SolidBrush(MenuBackground);
            graphics.FillPath(backgroundBrush, backgroundPath);
            using var borderPen = new Pen(MenuBorder, 2);
            graphics.DrawPath(borderPen, backgroundPath);

            DrawCatSilhouette(graphics, e.ToolStrip.Width);
            DrawCatFace(graphics, new Point(16, 4));
            using var titleFont = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold, GraphicsUnit.Point);
            using var subtitleFont = new Font("Microsoft YaHei UI", 8F, FontStyle.Regular, GraphicsUnit.Point);
            TextRenderer.DrawText(graphics, "guagua", titleFont, new Point(50, 2), MenuAccent);
            TextRenderer.DrawText(graphics, "Biscuit", subtitleFont, new Point(51, 21), MenuText);
            using var separatorPen = new Pen(Color.FromArgb(246, 218, 204));
            graphics.DrawLine(separatorPen, 16, 44, e.ToolStrip.Width - 17, 44);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled)
            {
                return;
            }

            var bounds = new Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2);
            using var path = CreateRoundedRectangle(bounds, 8);
            using var brush = new SolidBrush(MenuSelected);
            e.Graphics.FillPath(brush, path);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var color = e.Item.Enabled ? MenuText : Color.FromArgb(150, 132, 120);
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, color, e.TextFormat);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var bounds = e.ImageRectangle;
            var scale = MathF.Min(bounds.Width, bounds.Height) / 16f;
            if (scale <= 0f)
            {
                return;
            }

            using var brush = new SolidBrush(MenuAccent);
            var x = bounds.Left + bounds.Width / 2f;
            var y = bounds.Top + bounds.Height / 2f;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.FillEllipse(brush, x - 3.5f * scale, y - 0.5f * scale, 7f * scale, 5.5f * scale);
            e.Graphics.FillEllipse(brush, x - 5.3f * scale, y - 4.5f * scale, 2.8f * scale, 3.2f * scale);
            e.Graphics.FillEllipse(brush, x - 1.9f * scale, y - 6.1f * scale, 2.8f * scale, 3.2f * scale);
            e.Graphics.FillEllipse(brush, x + 1.7f * scale, y - 6.1f * scale, 2.8f * scale, 3.2f * scale);
            e.Graphics.FillEllipse(brush, x + 3.6f * scale, y - 4.4f * scale, 2.8f * scale, 3.2f * scale);
        }

        private static void DrawCatSilhouette(Graphics graphics, int menuWidth)
        {
            using var fill = new SolidBrush(Color.FromArgb(20, MenuAccent));
            using var tail = new Pen(Color.FromArgb(20, MenuAccent), 7F);
            var x = menuWidth - 70;
            graphics.FillEllipse(fill, x + 5, 23, 34, 22);
            graphics.FillEllipse(fill, x + 10, 10, 24, 23);
            graphics.FillPolygon(fill, new[]
            {
                new Point(x + 11, 16),
                new Point(x + 14, 4),
                new Point(x + 22, 14)
            });
            graphics.FillPolygon(fill, new[]
            {
                new Point(x + 24, 14),
                new Point(x + 34, 5),
                new Point(x + 34, 19)
            });
            graphics.DrawArc(tail, x + 28, 27, 24, 21, 285, 205);
        }

        private static void DrawCatFace(Graphics graphics, Point origin)
        {
            using var fill = new SolidBrush(MenuAccent);
            using var outline = new Pen(MenuAccent, 1.5F);
            using var eye = new SolidBrush(MenuBackground);
            var leftEar = new[] { new Point(origin.X + 2, origin.Y + 10), new Point(origin.X + 5, origin.Y), new Point(origin.X + 12, origin.Y + 8) };
            var rightEar = new[] { new Point(origin.X + 20, origin.Y + 8), new Point(origin.X + 27, origin.Y), new Point(origin.X + 30, origin.Y + 10) };
            graphics.FillPolygon(fill, leftEar);
            graphics.FillPolygon(fill, rightEar);
            graphics.FillEllipse(fill, origin.X, origin.Y + 5, 32, 27);
            graphics.FillEllipse(eye, origin.X + 8, origin.Y + 14, 3, 4);
            graphics.FillEllipse(eye, origin.X + 21, origin.Y + 14, 3, 4);
            graphics.DrawLine(outline, origin.X + 14, origin.Y + 22, origin.X + 18, origin.Y + 22);
            graphics.DrawLine(outline, origin.X + 16, origin.Y + 22, origin.X + 16, origin.Y + 25);
        }

        private static GraphicsPath CreateRoundedRectangle(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            var diameter = radius * 2;
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter - 1, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter - 1, bounds.Bottom - diameter - 1, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter - 1, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
