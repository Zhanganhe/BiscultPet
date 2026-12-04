namespace BiscuitPet.Desktop;

public sealed class DragDizzyTrigger
{
    private readonly int _requiredReversals;
    private readonly TimeSpan _window;
    private readonly int _minimumDistance;
    private readonly Queue<TimeSpan> _reversals = new();
    private int _direction;
    private int _directionDistance;
    private TimeSpan? _lastMovement;

    public DragDizzyTrigger(int requiredReversals, TimeSpan window, int minimumDistance)
    {
        if (requiredReversals <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(requiredReversals));
        }

        if (window <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(window));
        }

        if (minimumDistance < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumDistance));
        }

        _requiredReversals = requiredReversals;
        _window = window;
        _minimumDistance = minimumDistance;
    }

    public bool RegisterMovement(TimeSpan timestamp, int deltaX)
    {
        if (deltaX == 0)
        {
            return false;
        }

        if (_lastMovement is null || timestamp - _lastMovement > _window)
        {
            Reset();
        }

        var direction = Math.Sign(deltaX);
        if (_direction == 0)
        {
            _direction = direction;
            _directionDistance = Math.Abs(deltaX);
            _lastMovement = timestamp;
            return false;
        }

        if (direction == _direction)
        {
            _directionDistance += Math.Abs(deltaX);
            _lastMovement = timestamp;
            return false;
        }

        if (_directionDistance >= _minimumDistance)
        {
            _reversals.Enqueue(timestamp);
            while (_reversals.TryPeek(out var oldest) && timestamp - oldest > _window)
            {
                _reversals.Dequeue();
            }

            if (_reversals.Count >= _requiredReversals)
            {
                Reset();
                return true;
            }
        }

        _direction = direction;
        _directionDistance = Math.Abs(deltaX);
        _lastMovement = timestamp;
        return false;
    }

    public void Reset()
    {
        _reversals.Clear();
        _direction = 0;
        _directionDistance = 0;
        _lastMovement = null;
    }
}
