namespace BiscuitPet.Desktop;

public sealed class DoubleClickShatterTrigger
{
    private readonly int _requiredCount;
    private readonly TimeSpan _maximumInterval;
    private int _count;
    private TimeSpan _lastDoubleClick;

    public DoubleClickShatterTrigger(int requiredCount, TimeSpan maximumInterval)
    {
        if (requiredCount < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(requiredCount));
        }

        if (maximumInterval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumInterval));
        }

        _requiredCount = requiredCount;
        _maximumInterval = maximumInterval;
    }

    public bool RegisterDoubleClick(TimeSpan timestamp)
    {
        if (_count > 0 && timestamp - _lastDoubleClick <= _maximumInterval)
        {
            _count++;
        }
        else
        {
            _count = 1;
        }

        _lastDoubleClick = timestamp;
        if (_count < _requiredCount)
        {
            return false;
        }

        Reset();
        return true;
    }

    public void Reset()
    {
        _count = 0;
        _lastDoubleClick = TimeSpan.Zero;
    }
}
