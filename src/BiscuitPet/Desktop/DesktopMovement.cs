using System.Drawing;

namespace BiscuitPet.Desktop;

public static class DesktopMovement
{
    private const double PixelsPerSecond = 155;

    public static MovementResult GetNextX(
        int currentX,
        TimeSpan elapsed,
        Rectangle workingArea,
        int windowWidth,
        MovementDirection direction,
        int? contentWidth = null)
    {
        var distance = (int)(elapsed.TotalSeconds * PixelsPerSecond);
        if (direction == MovementDirection.Left)
        {
            var nextX = currentX - distance;
            var wrapped = contentWidth is { } visibleWidth
                ? nextX + (windowWidth - visibleWidth) / 2d <= workingArea.Left
                : nextX + windowWidth <= workingArea.Left;
            return wrapped
                ? new MovementResult(workingArea.Right, true)
                : new MovementResult(nextX, false);
        }

        var rightwardX = currentX + distance;
        var crossedRightEdge = contentWidth is { } width
            ? rightwardX + (windowWidth + width) / 2d >= workingArea.Right
            : rightwardX >= workingArea.Right;
        return crossedRightEdge
            ? new MovementResult(workingArea.Left - windowWidth, true)
            : new MovementResult(rightwardX, false);
    }
}

public readonly record struct MovementResult(int X, bool Wrapped);

public enum MovementDirection
{
    Left,
    Right
}
