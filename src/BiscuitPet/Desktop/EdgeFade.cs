namespace BiscuitPet.Desktop;

public sealed class EdgeFade
{
    private static readonly TimeSpan HalfDuration = TimeSpan.FromMilliseconds(180);
    private TimeSpan _elapsed;
    private bool _fadedOutNotified;

    public bool IsActive { get; private set; }

    public byte Opacity { get; private set; } = 255;

    public event Action? FadedOut;

    public void Begin()
    {
        IsActive = true;
        Opacity = 255;
        _elapsed = TimeSpan.Zero;
        _fadedOutNotified = false;
    }

    public void Update(TimeSpan elapsed)
    {
        if (!IsActive)
        {
            return;
        }

        _elapsed += elapsed;
        if (_elapsed < HalfDuration)
        {
            var fadeOutProgress = (float)(_elapsed / HalfDuration);
            Opacity = (byte)((int)((1f - fadeOutProgress) * 51) * 5);
            return;
        }

        Opacity = 0;
        if (!_fadedOutNotified)
        {
            _fadedOutNotified = true;
            FadedOut?.Invoke();
        }

        if (_elapsed >= HalfDuration * 2)
        {
            Cancel();
            return;
        }

        var progress = (float)((_elapsed - HalfDuration) / HalfDuration);
        Opacity = (byte)((int)(progress * 51) * 5);
    }

    public void Cancel()
    {
        IsActive = false;
        Opacity = 255;
        _elapsed = TimeSpan.Zero;
        _fadedOutNotified = false;
    }
}
