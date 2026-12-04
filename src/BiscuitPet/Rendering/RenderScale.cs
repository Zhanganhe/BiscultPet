using System.Drawing;
using BiscuitPet.State;

namespace BiscuitPet.Rendering;

public static class RenderScale
{
    private const float MaximumScale = 0.9f;
    private const float TypingRelativeScale = 0.85f;
    private const float EatRelativeScale = 0.85f;
    private const float StartleRelativeScale = 1.15f;
    private const float WindowPadding = 36f;

    public static float GetScale(PetState state, Size frameSize, Size windowSize)
    {
        var scale = Math.Min(
            MaximumScale,
            Math.Min(
                (windowSize.Width - WindowPadding) / frameSize.Width,
                (windowSize.Height - WindowPadding) / frameSize.Height));
        return state switch
        {
            PetState.Typing => scale * TypingRelativeScale,
            PetState.Eat => scale * EatRelativeScale,
            PetState.Startle => scale * StartleRelativeScale,
            _ => scale
        };
    }
}
