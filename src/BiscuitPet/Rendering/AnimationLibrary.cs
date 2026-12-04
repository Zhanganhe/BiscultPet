using System.Text.Json;
using BiscuitPet.State;

namespace BiscuitPet.Rendering;

public sealed record AnimationTiming(IReadOnlyList<int> Sequence, IReadOnlyList<TimeSpan> Durations)
{
    public static AnimationTiming Uniform(int frameCount, int framesPerSecond)
    {
        if (frameCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(frameCount));
        }

        if (framesPerSecond <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(framesPerSecond));
        }

        return new AnimationTiming(
            Enumerable.Range(0, frameCount).ToArray(),
            Enumerable.Repeat(TimeSpan.FromSeconds(1.0 / framesPerSecond), frameCount).ToArray());
    }
}

public sealed class AnimationLibrary : IDisposable
{
    private static readonly IReadOnlyDictionary<PetState, int> DefaultFps = new Dictionary<PetState, int>
    {
        [PetState.Sleep] = 3,
        [PetState.Groom] = 3,
        [PetState.Eat] = 2,
        [PetState.Dizzy] = 4,
        [PetState.Startle] = 3,
        [PetState.Typing] = 4,
        [PetState.Run] = 6,
        [PetState.Yarn] = 3,
        [PetState.YarnChase] = 6
    };

    private readonly Dictionary<PetState, List<Image>> _frames = new();
    private readonly Dictionary<PetState, AnimationTiming> _timings = new();

    public AnimationLibrary(string rootPath)
    {
        var manifestPath = Path.Combine(rootPath, "manifest.json");
        using var manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));

        foreach (var state in DefaultFps.Keys)
        {
            var folder = GetFolderName(state);
            var directory = Path.Combine(rootPath, folder);
            var frames = new List<Image>();
            foreach (var path in Directory.EnumerateFiles(directory, "frame-*.png").OrderBy(path => path, StringComparer.Ordinal))
            {
                using var source = Image.FromFile(path);
                frames.Add(new Bitmap(source));
            }

            if (frames.Count == 0)
            {
                throw new InvalidDataException($"No animation frames found for {state}.");
            }

            var sequence = Enumerable.Range(0, frames.Count).ToArray();
            var fps = DefaultFps[state];
            if (manifest.RootElement.TryGetProperty(folder, out var entry))
            {
                if (entry.TryGetProperty("fps", out var fpsElement))
                {
                    fps = (int)MathF.Round((float)fpsElement.GetDouble());
                }

                if (entry.TryGetProperty("sequence", out var sequenceElement))
                {
                    sequence = sequenceElement.EnumerateArray().Select(value => value.GetInt32()).ToArray();
                }
            }

            var durations = entry.TryGetProperty("durationsMs", out var durationsElement)
                ? durationsElement.EnumerateArray().Select(value => TimeSpan.FromMilliseconds(value.GetInt32())).ToArray()
                : Enumerable.Repeat(TimeSpan.FromSeconds(1.0 / fps), sequence.Length).ToArray();
            if (sequence.Length == 0
                || sequence.Length != durations.Length
                || sequence.Any(frame => frame < 0 || frame >= frames.Count)
                || durations.Any(duration => duration <= TimeSpan.Zero))
            {
                throw new InvalidDataException($"Invalid animation timing for {state}.");
            }

            _frames.Add(state, frames);
            _timings.Add(state, new AnimationTiming(sequence, durations));
        }
    }

    public IReadOnlyList<Image> GetFrames(PetState state) => _frames[state];

    public int GetFrameCount(PetState state) => _frames[state].Count;

    public int GetFps(PetState state)
    {
        var durations = _timings[state].Durations;
        return durations.Count == 0 ? 0 : (int)MathF.Round(1000f / (float)durations.Average(duration => duration.TotalMilliseconds));
    }

    public AnimationTiming GetTiming(PetState state) => _timings[state];

    public void Dispose()
    {
        foreach (var frames in _frames.Values)
        {
            foreach (var frame in frames)
            {
                frame.Dispose();
            }
        }

        _frames.Clear();
        _timings.Clear();
    }

    private static string GetFolderName(PetState state) => state switch
    {
        PetState.Sleep => "sleep",
        PetState.Groom => "groom",
        PetState.Eat => "eat",
        PetState.Dizzy => "dizzy",
        PetState.Startle => "startle",
        PetState.Typing => "typing",
        PetState.Run => "run",
        PetState.Yarn => "yarn",
        PetState.YarnChase => "yarn_chase",
        _ => throw new ArgumentOutOfRangeException(nameof(state))
    };
}
