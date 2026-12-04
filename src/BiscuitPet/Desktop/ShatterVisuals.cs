using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace BiscuitPet.Desktop;

public enum ShatterTheme
{
    Blue
}

public static class ShatterVisuals
{
    private const float BiterMouthX = 0.50f;
    private const float BiterMouthY = 0.57f;

    public static Color GetInteriorColor(ShatterTheme theme) => theme switch
    {
        ShatterTheme.Blue => Color.FromArgb(12, 72, 148),
        _ => throw new ArgumentOutOfRangeException(nameof(theme))
    };

    public static Bitmap CreateBlurredBackdrop(Image source)
    {
        var divisor = Math.Clamp((int)MathF.Round(MathF.Min(source.Width, source.Height) / 45f), 4, 12);
        using var reduced = new Bitmap(
            Math.Max(1, source.Width / divisor),
            Math.Max(1, source.Height / divisor),
            PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(reduced))
        {
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.DrawImage(source, 0, 0, reduced.Width, reduced.Height);
        }

        var result = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(result))
        {
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.DrawImage(reduced, 0, 0, result.Width, result.Height);
        }

        return result;
    }

    public static void Render(Graphics graphics, Size size, Point center, float progress, ShatterTheme theme)
    {
        Render(graphics, size, center, progress, theme, null);
    }

    public static void Render(
        Graphics graphics,
        Size size,
        Point center,
        float progress,
        ShatterTheme theme,
        Image? biter,
        Image? backdrop = null)
    {
        progress = Math.Clamp(progress, 0f, 1f);
        var crackColor = Color.FromArgb(238, 247, 255);
        var glassEdge = Color.FromArgb(92, 132, 174, 184);
        var reveal = SmoothStep(0.04f, 0.58f, progress);
        var flight = SmoothStep(0.14f, 0.9f, progress);
        var radius = 9f + reveal * MathF.Min(size.Width, size.Height) * 0.235f;
        var holeCenter = new PointF(center.X + 10f * reveal, center.Y - 2f * reveal);
        var crackNetwork = CreateCrackNetwork(size, holeCenter, radius);

        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (backdrop is not null)
        {
            DrawBackdropBlur(graphics, size, backdrop, holeCenter, radius, crackNetwork, reveal);
        }

        DrawCracks(graphics, crackNetwork, reveal, glassEdge, crackColor);
        DrawShards(graphics, size, holeCenter, flight, reveal, crackColor);
        DrawBiter(graphics, size, center, progress, biter);
        DrawBreakHole(graphics, holeCenter, radius, reveal, glassEdge, crackColor);
        DrawBiteMarks(graphics, holeCenter, radius, reveal);
    }

    private static void DrawBackdropBlur(
        Graphics graphics,
        Size size,
        Image backdrop,
        PointF center,
        float radius,
        List<List<PointF>> crackNetwork,
        float reveal)
    {
        using var holePath = new GraphicsPath();
        holePath.AddPolygon(CreateBiteOpening(center, radius * 1.02f));
        using var crackPath = new GraphicsPath();
        foreach (var crack in crackNetwork)
        {
            var visibleSegments = Math.Clamp((int)MathF.Ceiling(reveal * (crack.Count - 1)), 1, crack.Count - 1);
            crackPath.AddLines(crack.Take(visibleSegments + 1).ToArray());
        }

        using var widenPen = new Pen(Color.White, 9F);
        if (crackPath.PointCount > 0)
        {
            crackPath.Widen(widenPen);
        }

        using var mask = new Region(holePath);
        using var crackMask = new Region(crackPath);
        mask.Union(crackMask);
        var state = graphics.Save();
        graphics.SetClip(mask, CombineMode.Replace);
        graphics.DrawImage(backdrop, new Rectangle(0, 0, size.Width, size.Height));
        graphics.Restore(state);
    }

    private static List<List<PointF>> CreateCrackNetwork(Size size, PointF center, float radius)
    {
        var random = new Random(481516);
        var network = new List<List<PointF>>();
        var crackCount = 21;
        for (var index = 0; index < crackCount; index++)
        {
            var angle = (float)(random.NextDouble() * MathF.Tau);
            var direction = new PointF(MathF.Cos(angle), MathF.Sin(angle));
            var edgeDistance = GetDistanceToEdge(size, center, direction);
            var length = edgeDistance * (0.34f + (float)random.NextDouble() * 0.62f);
            var points = GrowCrack(random, center, direction, radius, length, 6 + random.Next(5));
            network.Add(points);
            var branchStart = Math.Min(points.Count - 2, 2 + random.Next(Math.Max(1, points.Count - 3)));
            AddBranches(random, network, points, branchStart, edgeDistance, 2);
        }

        return network;
    }

    private static void AddBranches(
        Random random,
        List<List<PointF>> network,
        List<PointF> points,
        int startIndex,
        float edgeDistance,
        int depth)
    {
        if (depth == 0 || startIndex <= 0 || startIndex >= points.Count)
        {
            return;
        }

        var origin = points[startIndex];
        var previous = points[startIndex - 1];
        var incoming = new PointF(origin.X - previous.X, origin.Y - previous.Y);
        var incomingAngle = MathF.Atan2(incoming.Y, incoming.X);
        var side = random.Next(2) == 0 ? -1f : 1f;
        var branchAngle = incomingAngle + side * (0.42f + (float)random.NextDouble() * 0.92f);
        var branchLength = edgeDistance * (0.1f + (float)random.NextDouble() * 0.18f) / depth;
        var branch = GrowCrack(
            random,
            origin,
            new PointF(MathF.Cos(branchAngle), MathF.Sin(branchAngle)),
            0f,
            branchLength,
            3 + random.Next(3));
        network.Add(branch);
        if (branch.Count > 2)
        {
            AddBranches(random, network, branch, 2, edgeDistance, depth - 1);
        }
    }

    private static void DrawCracks(
        Graphics graphics,
        List<List<PointF>> crackNetwork,
        float reveal,
        Color edgeColor,
        Color color)
    {
        using var edgePen = new Pen(Color.FromArgb((int)(95 * reveal), edgeColor), 3.2F);
        using var pen = new Pen(Color.FromArgb((int)(205 * reveal), color), 1.3F);
        foreach (var points in crackNetwork)
        {
            var visibleSegments = Math.Clamp((int)MathF.Ceiling(reveal * (points.Count - 1)), 1, points.Count - 1);
            DrawCrackSegment(graphics, points, visibleSegments, edgePen, pen);
        }
    }

    private static List<PointF> GrowCrack(
        Random random,
        PointF start,
        PointF direction,
        float radius,
        float length,
        int segmentCount)
    {
        var points = new List<PointF>
        {
            new(
                start.X + direction.X * radius * 0.76f,
                start.Y + direction.Y * radius * 0.76f)
        };
        var angle = MathF.Atan2(direction.Y, direction.X);
        var segmentLength = length / segmentCount;
        for (var segment = 0; segment < segmentCount; segment++)
        {
            angle += (float)(random.NextDouble() - 0.5) * 0.72f;
            var previous = points[^1];
            var distance = segmentLength * (0.7f + (float)random.NextDouble() * 0.65f);
            points.Add(new PointF(
                previous.X + MathF.Cos(angle) * distance,
                previous.Y + MathF.Sin(angle) * distance));
        }

        return points;
    }

    private static void DrawCrackSegment(
        Graphics graphics,
        List<PointF> points,
        int visibleSegments,
        Pen edgePen,
        Pen pen)
    {
        for (var segment = 1; segment <= visibleSegments; segment++)
        {
            graphics.DrawLine(edgePen, points[segment - 1], points[segment]);
            graphics.DrawLine(pen, points[segment - 1], points[segment]);
        }
    }

    private static void DrawShards(
        Graphics graphics,
        Size size,
        PointF center,
        float flight,
        float reveal,
        Color crackColor)
    {
        var random = new Random(90210);
        var maxDistance = MathF.Max(size.Width, size.Height) * 0.52f;
        for (var index = 0; index < 36; index++)
        {
            var angle = (float)(random.NextDouble() * MathF.Tau);
            var direction = new PointF(MathF.Cos(angle), MathF.Sin(angle));
            var distance = (20f + (float)random.NextDouble() * maxDistance) * flight;
            var shardCenter = new PointF(
                center.X + direction.X * distance,
                center.Y + direction.Y * distance);
            var shardSize = 4f + (float)random.NextDouble() * 16f;
            var rotation = angle + (float)(random.NextDouble() - 0.5) * 1.8f + flight * 2.1f;
            var cosine = MathF.Cos(rotation);
            var sine = MathF.Sin(rotation);
            var local = new[]
            {
                new PointF(-shardSize * 0.75f, shardSize * 0.42f),
                new PointF(shardSize * 0.08f, -shardSize),
                new PointF(shardSize * 0.85f, shardSize * 0.3f)
            };
            var polygon = local.Select(point => new PointF(
                shardCenter.X + point.X * cosine - point.Y * sine,
                shardCenter.Y + point.X * sine + point.Y * cosine)).ToArray();
            using var brush = new SolidBrush(Color.FromArgb((int)(18 + reveal * 48), 226, 240, 250));
            using var pen = new Pen(Color.FromArgb((int)(55 + reveal * 85), crackColor), 1F);
            graphics.FillPolygon(brush, polygon);
            graphics.DrawPolygon(pen, polygon);
        }
    }

    private static void DrawBiter(
        Graphics graphics,
        Size size,
        Point center,
        float progress,
        Image? biter)
    {
        if (biter is null)
        {
            return;
        }

        var approach = SmoothStep(0.01f, 0.25f, progress);
        var recoil = SmoothStep(0.78f, 1f, progress);
        var catWidth = MathF.Min(MathF.Max(size.Width * 0.62f, 150f), 260f);
        var catHeight = catWidth * biter.Height / biter.Width;
        var offsetY = -62f * (1f - approach) - 24f * recoil;
        var destination = new RectangleF(
            center.X - catWidth * BiterMouthX,
            center.Y - catHeight * BiterMouthY + offsetY,
            catWidth,
            catHeight);
        using var attributes = new ImageAttributes();
        var matrix = new ColorMatrix();
        matrix.Matrix33 = approach;
        attributes.SetColorMatrix(matrix);
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.DrawImage(
            biter,
            Rectangle.Round(destination),
            0f,
            0f,
            biter.Width,
            biter.Height,
            GraphicsUnit.Pixel,
            attributes);
    }

    private static void DrawBreakHole(
        Graphics graphics,
        PointF center,
        float radius,
        float reveal,
        Color edgeColor,
        Color crackColor)
    {
        var points = CreateBiteOpening(center, radius);
        var rimPoints = CreateBiteOpening(center, radius * 1.14f);
        using var rimPen = new Pen(Color.FromArgb((int)(120 * reveal), edgeColor), 4.5F);
        graphics.DrawPolygon(rimPen, rimPoints);

        using var holePen = new Pen(Color.FromArgb((int)(225 * reveal), crackColor), 2F);
        graphics.DrawPolygon(holePen, points);

        using var innerPen = new Pen(Color.FromArgb((int)(55 * reveal), 255, 255, 255), 4F);
        graphics.DrawArc(
            innerPen,
            new RectangleF(center.X - radius * 0.65f, center.Y - radius * 0.48f, radius * 1.3f, radius * 0.96f),
            12,
            156);
    }

    private static PointF[] CreateBiteOpening(PointF center, float radius)
    {
        var random = new Random(2207);
        var angles = Enumerable.Range(0, 28)
            .Select(_ => (float)(random.NextDouble() * MathF.Tau))
            .OrderBy(angle => angle)
            .ToArray();
        var points = new PointF[angles.Length];
        for (var index = 0; index < angles.Length; index++)
        {
            var radial = radius * (0.76f + (float)random.NextDouble() * 0.34f);
            var topFlatten = MathF.Sin(angles[index]) < -0.72f ? 0.82f : 1f;
            points[index] = new PointF(
                center.X + MathF.Cos(angles[index]) * radial * 1.16f * topFlatten,
                center.Y + MathF.Sin(angles[index]) * radial * 0.78f * topFlatten);
        }

        return points;
    }

    private static void DrawBiteMarks(Graphics graphics, PointF center, float radius, float reveal)
    {
        using var toothBrush = new SolidBrush(Color.FromArgb((int)(235 * reveal), 255, 253, 246));
        var leftFang = new[]
        {
            new PointF(center.X - radius * 0.56f, center.Y - radius * 0.42f),
            new PointF(center.X - radius * 0.35f, center.Y - radius * 0.45f),
            new PointF(center.X - radius * 0.49f, center.Y - radius * 0.08f)
        };
        var rightFang = new[]
        {
            new PointF(center.X + radius * 0.24f, center.Y - radius * 0.5f),
            new PointF(center.X + radius * 0.46f, center.Y - radius * 0.43f),
            new PointF(center.X + radius * 0.35f, center.Y - radius * 0.12f)
        };
        graphics.FillPolygon(toothBrush, leftFang);
        graphics.FillPolygon(toothBrush, rightFang);
    }

    private static float GetDistanceToEdge(Size size, PointF center, PointF direction)
    {
        var horizontal = Math.Abs(direction.X) < 0.00001f
            ? float.PositiveInfinity
            : direction.X > 0
                ? (size.Width - center.X) / direction.X
                : (0 - center.X) / direction.X;
        var vertical = Math.Abs(direction.Y) < 0.00001f
            ? float.PositiveInfinity
            : direction.Y > 0
                ? (size.Height - center.Y) / direction.Y
                : (0 - center.Y) / direction.Y;
        return MathF.Min(horizontal, vertical);
    }

    private static float SmoothStep(float start, float end, float value)
    {
        var amount = Math.Clamp((value - start) / (end - start), 0f, 1f);
        return amount * amount * (3f - 2f * amount);
    }
}
