using System;
using System.Threading;
using System.Threading.Tasks;

namespace MetacriticScore.Core
{
    /// <summary>
    /// Serializes outgoing requests and enforces a minimum interval between request starts.
    /// </summary>
    public sealed class RequestThrottle
    {
        private readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);
        private readonly Func<DateTimeOffset> clock;
        private readonly Func<TimeSpan, CancellationToken, Task> delay;
        private DateTimeOffset? lastRequestAt;

        public RequestThrottle(
            Func<DateTimeOffset>? clock = null,
            Func<TimeSpan, CancellationToken, Task>? delay = null)
        {
            this.clock = clock ?? (() => DateTimeOffset.UtcNow);
            this.delay = delay ?? ((timeSpan, token) => Task.Delay(timeSpan, token));
        }

        public async Task WaitAsync(TimeSpan minimumInterval, CancellationToken cancellationToken)
        {
            if (minimumInterval < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(minimumInterval));
            }

            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (lastRequestAt.HasValue)
                {
                    var elapsed = clock() - lastRequestAt.Value;
                    if (elapsed < TimeSpan.Zero)
                    {
                        elapsed = TimeSpan.Zero;
                    }

                    var remaining = minimumInterval - elapsed;
                    if (remaining > TimeSpan.Zero)
                    {
                        await delay(remaining, cancellationToken).ConfigureAwait(false);
                    }
                }

                lastRequestAt = clock();
            }
            finally
            {
                gate.Release();
            }
        }
    }
}
