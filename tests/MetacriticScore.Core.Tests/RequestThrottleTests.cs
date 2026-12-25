using System;
using System.Threading;
using System.Threading.Tasks;
using MetacriticScore.Core;
using Xunit;

namespace MetacriticScore.Core.Tests
{
    public class RequestThrottleTests
    {
        [Fact]
        public async Task WaitAsync_FirstCallDoesNotDelay()
        {
            var clock = new FakeClock();
            var throttle = new RequestThrottle(clock.Reader, clock.Delay);

            await throttle.WaitAsync(TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.Empty(clock.Delays);
        }

        [Fact]
        public async Task WaitAsync_WaitsRemainingIntervalBetweenRequests()
        {
            var clock = new FakeClock();
            var throttle = new RequestThrottle(clock.Reader, clock.Delay);

            await throttle.WaitAsync(TimeSpan.FromSeconds(2), CancellationToken.None);
            clock.Now += TimeSpan.FromMilliseconds(500);
            await throttle.WaitAsync(TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.Single(clock.Delays);
            Assert.Equal(TimeSpan.FromMilliseconds(1500), clock.Delays[0]);
        }

        [Fact]
        public async Task WaitAsync_DoesNotDelayWhenIntervalHasAlreadyElapsed()
        {
            var clock = new FakeClock();
            var throttle = new RequestThrottle(clock.Reader, clock.Delay);

            await throttle.WaitAsync(TimeSpan.FromSeconds(2), CancellationToken.None);
            clock.Now += TimeSpan.FromSeconds(5);
            await throttle.WaitAsync(TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.Empty(clock.Delays);
        }

        [Fact]
        public async Task WaitAsync_SerializesConcurrentRequests()
        {
            var clock = new FakeClock();
            var delayStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseDelay = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var delayCalls = 0;
            var activeDelays = 0;
            var maxActiveDelays = 0;
            var interval = TimeSpan.FromSeconds(2);

            async Task Delay(TimeSpan duration, CancellationToken cancellationToken)
            {
                Interlocked.Increment(ref delayCalls);
                var active = Interlocked.Increment(ref activeDelays);
                maxActiveDelays = Math.Max(maxActiveDelays, active);
                delayStarted.TrySetResult(true);
                await releaseDelay.Task.ConfigureAwait(false);
                Interlocked.Decrement(ref activeDelays);
            }

            var throttle = new RequestThrottle(clock.Reader, Delay);
            await throttle.WaitAsync(interval, CancellationToken.None);

            var first = throttle.WaitAsync(interval, CancellationToken.None);
            await delayStarted.Task;
            var second = throttle.WaitAsync(interval, CancellationToken.None);
            await Task.Delay(50);

            Assert.Equal(1, delayCalls);
            Assert.False(second.IsCompleted);

            releaseDelay.SetResult(true);
            await Task.WhenAll(first, second);

            Assert.Equal(1, maxActiveDelays);
            Assert.Equal(2, delayCalls);
        }
    }
}
