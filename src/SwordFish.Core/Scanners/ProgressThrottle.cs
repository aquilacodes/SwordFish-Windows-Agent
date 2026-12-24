namespace SwordFish.Core.Scanners;

/// <summary>Passes on at most ten progress messages a second, so a fast scan doesn't flood the UI.</summary>
internal sealed class ProgressThrottle(IProgress<string>? progress)
{
    private long _next;

    public void Report(Func<string> message)
    {
        if (progress is null || Environment.TickCount64 < _next)
        {
            return;
        }

        _next = Environment.TickCount64 + 100;
        progress.Report(message());
    }
}
