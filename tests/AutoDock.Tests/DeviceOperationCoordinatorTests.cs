using AutoDock.GameConnection.Services;

namespace AutoDock.Tests;

internal static class DeviceOperationCoordinatorTests
{
    [TestCase("C01")]
    public static async Task C01_SameSerialRunsInOrder()
    {
        var coordinator = new DeviceOperationCoordinator();
        var events = new List<string>();
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var first = coordinator.EnqueueAsync("emulator-5554", async () =>
        {
            lock (events) events.Add("first-start");
            firstStarted.SetResult(true);
            await release.Task;
            lock (events) events.Add("first-end");
            return 1;
        });
        await firstStarted.Task;
        var second = coordinator.EnqueueAsync("emulator-5554", () =>
        {
            lock (events) events.Add("second");
            return Task.FromResult(2);
        });

        await Task.Delay(50);
        Check.Sequence(new[] { "first-start" }, Snapshot(events), "second operation waits for first");
        Check.True(coordinator.IsBusy("emulator-5554"), "serial is busy while first operation runs");

        release.SetResult(true);
        Check.Sequence(new[] { 1, 2 }, await Task.WhenAll(first, second), "results keep queue order");
        Check.Sequence(new[] { "first-start", "first-end", "second" }, Snapshot(events), "operation order");
        await WaitUntilIdleAsync(coordinator, "emulator-5554");
    }

    [TestCase("C02")]
    public static async Task C02_DifferentSerialsRunConcurrently()
    {
        var coordinator = new DeviceOperationCoordinator();
        var releaseFirst = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var first = coordinator.EnqueueAsync("emulator-5554", async () =>
        {
            firstStarted.SetResult(true);
            await releaseFirst.Task;
            return "a";
        });
        await firstStarted.Task;
        var second = coordinator.EnqueueAsync("emulator-5556", () => Task.FromResult("b"));

        Check.Equal("b", await second.WaitAsync(TimeSpan.FromSeconds(2)), "second serial runs while first is blocked");
        Check.True(!first.IsCompleted, "first serial remains blocked");
        releaseFirst.SetResult(true);
        Check.Equal("a", await first, "first serial result");
        await WaitUntilIdleAsync(coordinator, "emulator-5554");
        await WaitUntilIdleAsync(coordinator, "emulator-5556");
    }

    [TestCase("C03")]
    public static async Task C03_FailureDoesNotBlockNextOperation()
    {
        var coordinator = new DeviceOperationCoordinator();
        var failed = coordinator.EnqueueAsync<int>("serial-1", () =>
            Task.FromException<int>(new InvalidOperationException("boom")));
        await Check.ThrowsAsync<InvalidOperationException>(() => failed, "first operation fails");

        var next = await coordinator.EnqueueAsync("serial-1", () => Task.FromResult(7));
        Check.Equal(7, next, "later operation still runs after failure");

        var marker = 0;
        await coordinator.EnqueueAsync("serial-1", () =>
        {
            marker = 1;
            return Task.CompletedTask;
        });
        Check.Equal(1, marker, "non-generic overload runs");
        await WaitUntilIdleAsync(coordinator, "serial-1");
    }

    [TestCase("C04")]
    public static async Task C04_CanceledQueuedOperationDoesNotRunOrBlock()
    {
        var coordinator = new DeviceOperationCoordinator();
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var first = coordinator.EnqueueAsync("serial-2", async () =>
        {
            firstStarted.SetResult(true);
            await release.Task;
            return 1;
        });
        await firstStarted.Task;

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var ran = false;
        var canceled = coordinator.EnqueueAsync("serial-2", () =>
        {
            ran = true;
            return Task.FromResult(2);
        }, cancellation.Token);
        var third = coordinator.EnqueueAsync("serial-2", () => Task.FromResult(3));

        release.SetResult(true);
        await Check.ThrowsAsync<OperationCanceledException>(() => canceled, "queued operation is canceled");
        Check.True(!ran, "canceled operation must not run");
        Check.Equal(1, await first, "first result");
        Check.Equal(3, await third, "operation after canceled one still runs");
        await WaitUntilIdleAsync(coordinator, "serial-2");
    }

    [TestCase("C05")]
    public static async Task C05_SerialKeyIsTrimmedAndCaseInsensitive()
    {
        var coordinator = new DeviceOperationCoordinator();
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var first = coordinator.EnqueueAsync("emulator-5554", async () =>
        {
            firstStarted.SetResult(true);
            await release.Task;
            return 1;
        });
        await firstStarted.Task;
        var second = coordinator.EnqueueAsync("  EMULATOR-5554  ", () => Task.FromResult(2));

        await Task.Delay(50);
        Check.True(!second.IsCompleted, "trimmed serial with different case shares the same queue");
        release.SetResult(true);
        Check.Equal(1, await first, "first result");
        Check.Equal(2, await second, "second result");
        await WaitUntilIdleAsync(coordinator, "emulator-5554");
    }

    private static string[] Snapshot(List<string> events)
    {
        lock (events) return events.ToArray();
    }

    private static async Task WaitUntilIdleAsync(DeviceOperationCoordinator coordinator, string serial)
    {
        for (var attempt = 0; attempt < 50 && coordinator.IsBusy(serial); attempt++)
            await Task.Delay(10);
        Check.True(!coordinator.IsBusy(serial), "idle serial is removed from the queue map");
    }
}
