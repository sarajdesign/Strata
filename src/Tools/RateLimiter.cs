namespace Studio.Tools;

public static class RateLimiter
{
    private static readonly TimeSpan MinDelay = TimeSpan.FromMilliseconds(3500);
    private static DateTime _lastRequest = DateTime.MinValue;
    private static readonly SemaphoreSlim Semaphore = new(1, 1);

    public static async Task ThrottleAsync()
    {
        await Semaphore.WaitAsync();
        try
        {
            DateTime now = DateTime.UtcNow;
            TimeSpan elapsed = now - _lastRequest;
            if (elapsed < MinDelay)
            {
                int waitMs = (int)(MinDelay - elapsed).TotalMilliseconds;
                await Task.Delay(waitMs);
            }
            _lastRequest = DateTime.UtcNow;
        }
        finally
        {
            Semaphore.Release();
        }
    }
}
