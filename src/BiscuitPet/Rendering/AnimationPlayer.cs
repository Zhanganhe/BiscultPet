using BiscuitPet.State;

namespace BiscuitPet.Rendering;

public sealed class AnimationPlayer
{
    private readonly Func<PetState, int> _frameCount;
    private readonly Func<PetState, AnimationTiming> _getTiming;
    private AnimationTiming _timing;
    private TimeSpan _elapsed;
    private int _playbackIndex;

    public AnimationPlayer(
        Func<PetState, int> frameCount,
        Func<PetState, AnimationTiming> timing,
        PetState initialState)
    {
        _frameCount = frameCount;
        _getTiming = timing;
        _timing = AnimationTiming.Uniform(frameCount(initialState), 1);
        SetState(initialState);
    }

    public PetState State { get; private set; }

    public int FrameIndex { get; private set; }

    public void SetState(PetState state)
    {
        State = state;
        _playbackIndex = 0;
        _elapsed = TimeSpan.Zero;
        _timing = _getTiming(state);
        FrameIndex = _timing.Sequence[0];
    }

    public void Update(TimeSpan elapsed)
    {
        _elapsed += elapsed;
        while (_elapsed >= _timing.Durations[_playbackIndex])
        {
            _elapsed -= _timing.Durations[_playbackIndex];
            _playbackIndex = (_playbackIndex + 1) % _timing.Sequence.Count;
            FrameIndex = _timing.Sequence[_playbackIndex];
        }
    }
}
