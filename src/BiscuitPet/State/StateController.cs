using BiscuitPet.Keyboard;

namespace BiscuitPet.State;

public sealed class StateController
{
    private static readonly TimeSpan DefaultTypingReleaseDelay = TimeSpan.FromMilliseconds(350);
    private static readonly TimeSpan DefaultStartleDuration = TimeSpan.FromMilliseconds(1800);
    private static readonly TimeSpan DefaultDizzyDuration = TimeSpan.FromSeconds(4);

    private readonly KeyboardLayout _keyboardLayout = new();
    private readonly Func<double> _randomValue;
    private readonly HashSet<string> _pressedKeys = new(StringComparer.Ordinal);
    private TimeSpan? _typingReleaseElapsed;
    private TimeSpan? _startleRemaining;
    private TimeSpan? _dizzyRemaining;
    private PetState _stateBeforeStartle = PetState.Sleep;
    private PetState _stateBeforeDizzy = PetState.Sleep;

    public StateController(Func<double>? randomValue = null, TimeSpan? typingReleaseDelay = null)
        : this(typingReleaseDelay ?? DefaultTypingReleaseDelay, DefaultStartleDuration, randomValue)
    {
    }

    public StateController(TimeSpan typingReleaseDelay, Func<double>? randomValue = null)
        : this(typingReleaseDelay, DefaultStartleDuration, randomValue)
    {
    }

    public StateController(TimeSpan typingReleaseDelay, TimeSpan startleDuration, Func<double>? randomValue = null)
        : this(typingReleaseDelay, startleDuration, DefaultDizzyDuration, randomValue)
    {
    }

    public StateController(
        TimeSpan typingReleaseDelay,
        TimeSpan startleDuration,
        TimeSpan dizzyDuration,
        Func<double>? randomValue = null)
    {
        _randomValue = randomValue ?? Random.Shared.NextDouble;
        TypingReleaseDelay = typingReleaseDelay;
        StartleDuration = startleDuration;
        DizzyDuration = dizzyDuration;
    }

    public PetState CurrentState { get; private set; } = PetState.Sleep;

    public PetState TypingPreviousState { get; private set; } = PetState.Sleep;

    public string? LastKeyCode { get; private set; }

    public TimeSpan TypingReleaseDelay { get; }

    public TimeSpan StartleDuration { get; }

    public TimeSpan DizzyDuration { get; }

    public PetState PickNextState() => PickNextState(_randomValue());

    public PetState PickNextState(double sample)
    {
        if (sample < 0 || sample >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(sample));
        }

        if (sample < 0.45)
        {
            return PetState.Sleep;
        }

        if (sample < 0.65)
        {
            return PetState.Groom;
        }

        if (sample < 0.80)
        {
            return PetState.Eat;
        }

        if (sample < 0.90)
        {
            return PetState.Run;
        }

        if (sample < 0.97)
        {
            return PetState.Yarn;
        }

        return PetState.YarnChase;
    }

    public void SelectState(PetState state)
    {
        if (state == PetState.Startle)
        {
            NotifyClick();
            return;
        }

        CurrentState = state;
        _startleRemaining = null;
        _dizzyRemaining = null;
        if (state != PetState.Typing)
        {
            TypingPreviousState = state;
            _typingReleaseElapsed = null;
        }
    }

    public void NotifyClick()
    {
        if (CurrentState is PetState.Typing or PetState.Startle or PetState.Dizzy)
        {
            return;
        }

        _stateBeforeStartle = CurrentState;
        _startleRemaining = StartleDuration;
        CurrentState = PetState.Startle;
        _typingReleaseElapsed = null;
    }

    public void NotifyDragDizzy()
    {
        if (CurrentState is PetState.Typing or PetState.Startle or PetState.Dizzy)
        {
            return;
        }

        _stateBeforeDizzy = CurrentState;
        _dizzyRemaining = DizzyDuration;
        CurrentState = PetState.Dizzy;
        _startleRemaining = null;
        _typingReleaseElapsed = null;
    }

    public void NotifyKeyDown(string code)
    {
        if (_keyboardLayout.FindByCode(code) is null || !_pressedKeys.Add(code))
        {
            return;
        }

        if (CurrentState == PetState.Dizzy)
        {
            CurrentState = _stateBeforeDizzy;
            _dizzyRemaining = null;
        }

        if (CurrentState == PetState.Startle)
        {
            CurrentState = _stateBeforeStartle;
            _startleRemaining = null;
        }

        if (CurrentState != PetState.Typing)
        {
            TypingPreviousState = CurrentState;
        }

        CurrentState = PetState.Typing;
        LastKeyCode = code;
        _typingReleaseElapsed = null;
    }

    public void NotifyKeyUp(string code)
    {
        if (!_pressedKeys.Remove(code) || _pressedKeys.Count > 0 || CurrentState != PetState.Typing)
        {
            return;
        }

        _typingReleaseElapsed = TimeSpan.Zero;
        RestoreAfterTypingReleaseIfReady();
    }

    public void Update(TimeSpan elapsed)
    {
        if (_dizzyRemaining is not null)
        {
            _dizzyRemaining -= elapsed;
            if (_dizzyRemaining <= TimeSpan.Zero)
            {
                CurrentState = _stateBeforeDizzy;
                _dizzyRemaining = null;
                return;
            }
        }

        if (_startleRemaining is not null)
        {
            _startleRemaining -= elapsed;
            if (_startleRemaining <= TimeSpan.Zero)
            {
                CurrentState = _stateBeforeStartle;
                _startleRemaining = null;
                return;
            }
        }

        if (_typingReleaseElapsed is null)
        {
            return;
        }

        _typingReleaseElapsed += elapsed;
        RestoreAfterTypingReleaseIfReady();
    }

    private void RestoreAfterTypingReleaseIfReady()
    {
        if (_pressedKeys.Count != 0
            || CurrentState != PetState.Typing
            || _typingReleaseElapsed < TypingReleaseDelay)
        {
            return;
        }

        CurrentState = TypingPreviousState;
        _typingReleaseElapsed = null;
    }
}
