using System.Drawing;

namespace BiscuitPet.Rendering;

public static class StartleMotion
{
    public static PointF GetOffset(int frameIndex, int frameCount)
    {
        if (frameCount <= 1)
        {
            return PointF.Empty;
        }

        var progress = Math.Clamp(frameIndex / (float)(frameCount - 1), 0f, 1f);
        if (progress >= 1f)
        {
            return PointF.Empty;
        }

        var decay = 1f - progress;
        var shake = MathF.Sin(frameIndex * 2.1f) * 6f * decay;
        var lift = MathF.Sin(progress * MathF.PI) * 12f;
        return new PointF(shake, -lift);
    }
}
