namespace BiscuitPet.State;

public sealed class StateTransition
{
    private static readonly TimeSpan FadeDuration = TimeSpan.FromMilliseconds(500);
    private TimeSpan _elapsed;
    private bool _stateChanged;

    public PetState? PendingState { get; private set; }

    public byte Opacity { get; private set; } = 255;

    public bool IsTransitioning => PendingState.HasValue;

    public event Action<PetState>? StateChanged;

    public void Begin(PetState state)
    {
        if (PendingState.HasValue)
        {
            return;
        }

        PendingState = state;
        Opacity = 255;
        _elapsed = TimeSpan.Zero;
        _stateChanged = false;
    }

    public void Update(TimeSpan elapsed)
    {
        if (PendingState is not { } pendingState)
        {
            return;
        }

        _elapsed += elapsed;
        if (!_stateChanged)
        {
            var progress = Math.Clamp((float)(_elapsed / FadeDuration), 0f, 1f);
            Opacity = (byte)MathF.Round(255f * (1f - progress));
            if (_elapsed < FadeDuration)
            {
                return;
            }

            _stateChanged = true;
            StateChanged?.Invoke(pendingState);
            return;
        }

        var fadeInProgress = Math.Clamp((float)((_elapsed - FadeDuration) / FadeDuration), 0f, 1f);
        Opacity = (byte)MathF.Round(255f * fadeInProgress);
        if (_elapsed >= FadeDuration * 2)
        {
            Cancel();
        }
    }

    public void Cancel()
    {
        PendingState = null;
        Opacity = 255;
        _elapsed = TimeSpan.Zero;
        _stateChanged = false;
    }
}
