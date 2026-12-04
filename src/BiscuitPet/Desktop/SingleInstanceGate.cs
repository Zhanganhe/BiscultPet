namespace BiscuitPet.Desktop;

public sealed class SingleInstanceGate : IDisposable
{
    private readonly Mutex? _mutex;
    private bool _disposed;

    public SingleInstanceGate(string name)
    {
        _mutex = new Mutex(false, name);
        try
        {
            IsOwner = _mutex.WaitOne(TimeSpan.Zero, false);
        }
        catch (AbandonedMutexException)
        {
            IsOwner = true;
        }
    }

    public bool IsOwner { get; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (IsOwner)
        {
            _mutex?.ReleaseMutex();
        }

        _mutex?.Dispose();
    }
}
