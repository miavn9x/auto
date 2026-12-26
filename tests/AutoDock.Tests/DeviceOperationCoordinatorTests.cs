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

    [TestCase("C06")]
    public static async Task C06_SameDeviceKeyRunsInOrder()
    {
        var coordinator = new DeviceOperationCoordinator();
        var events = new List<string>();
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var first = coordinator.EnqueueByDeviceKeyAsync("row:instance-1", async () =>
        {
            lock (events) events.Add("first-start");
            firstStarted.SetResult(true);
            await release.Task;
            lock (events) events.Add("first-end");
            return 1;
        });
        await firstStarted.Task;
        var second = coordinator.EnqueueByDeviceKeyAsync("row:instance-1", () =>
        {
            lock (events) events.Add("second");
            return Task.FromResult(2);
        });
        var marker = 0;
        var third = coordinator.EnqueueByDeviceKeyAsync("row:instance-1", () =>
        {
            marker = 1;
            return Task.CompletedTask;
        });

        await Task.Delay(50);
        Check.Sequence(new[] { "first-start" }, Snapshot(events), "later device-key operations wait for first");
        Check.True(coordinator.IsBusyByDeviceKey("row:instance-1"), "device key is busy while first operation runs");
        Check.Equal(0, marker, "non-generic device-key operation waits for earlier operations");

        release.SetResult(true);
        Check.Sequence(new[] { 1, 2 }, await Task.WhenAll(first, second), "device-key results keep queue order");
        await third;
        Check.Equal(1, marker, "non-generic device-key operation runs");
        Check.Sequence(new[] { "first-start", "first-end", "second" }, Snapshot(events), "device-key operation order");
        await WaitUntilIdleByDeviceKeyAsync(coordinator, "row:instance-1");
    }

    [TestCase("C07")]
    public static async Task C07_DeviceKeyIsTrimmedCaseInsensitiveAndIndependentFromSerialQueue()
    {
        var coordinator = new DeviceOperationCoordinator();
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var first = coordinator.EnqueueByDeviceKeyAsync("device-key-a", async () =>
        {
            firstStarted.SetResult(true);
            await release.Task;
            return 1;
        });
        await firstStarted.Task;
        var sameKey = coordinator.EnqueueByDeviceKeyAsync("  DEVICE-KEY-A  ", () => Task.FromResult(2));
        var otherKey = coordinator.EnqueueByDeviceKeyAsync("device-key-b", () => Task.FromResult(3));
        var serialWithSameText = coordinator.EnqueueAsync("device-key-a", () => Task.FromResult(4));

        Check.Equal(3, await otherKey.WaitAsync(TimeSpan.FromSeconds(2)), "other device key runs concurrently");
        Check.Equal(4, await serialWithSameText.WaitAsync(TimeSpan.FromSeconds(2)), "serial queue is independent from device-key queue");
        await WaitUntilIdleAsync(coordinator, "device-key-a");

        await Task.Delay(50);
        Check.True(!sameKey.IsCompleted, "trimmed key with different case shares the device-key queue");
        Check.True(coordinator.IsBusyByDeviceKey("DEVICE-KEY-A"), "device key is busy");
        Check.True(!coordinator.IsBusy("device-key-a"), "serial queue with same text is not busy");

        release.SetResult(true);
        Check.Equal(1, await first, "first result");
        Check.Equal(2, await sameKey, "same trimmed/case-insensitive key result");
        await WaitUntilIdleByDeviceKeyAsync(coordinator, "device-key-a");
    }

    [TestCase("C08")]
    public static async Task C08_DeviceKeyFailureAndCancellationDoNotBlockNextOperation()
    {
        var coordinator = new DeviceOperationCoordinator();
        var failed = coordinator.EnqueueByDeviceKeyAsync<int>("device-key-c", () =>
            Task.FromException<int>(new InvalidOperationException("boom")));
        await Check.ThrowsAsync<InvalidOperationException>(() => failed, "first device-key operation fails");

        var next = await coordinator.EnqueueByDeviceKeyAsync("device-key-c", () => Task.FromResult(7));
        Check.Equal(7, next, "later device-key operation still runs after failure");
        await WaitUntilIdleByDeviceKeyAsync(coordinator, "device-key-c");

        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = coordinator.EnqueueByDeviceKeyAsync("device-key-c", async () =>
        {
            firstStarted.SetResult(true);
            await release.Task;
            return 1;
        });
        await firstStarted.Task;

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var ran = false;
        var canceled = coordinator.EnqueueByDeviceKeyAsync("device-key-c", () =>
        {
            ran = true;
            return Task.FromResult(2);
        }, cancellation.Token);
        var third = coordinator.EnqueueByDeviceKeyAsync("device-key-c", () => Task.FromResult(3));

        release.SetResult(true);
        await Check.ThrowsAsync<OperationCanceledException>(() => canceled, "queued device-key operation is canceled");
        Check.True(!ran, "canceled device-key operation must not run");
        Check.Equal(1, await first, "first result");
        Check.Equal(3, await third, "operation after canceled device-key operation still runs");
        await WaitUntilIdleByDeviceKeyAsync(coordinator, "device-key-c");
    }

    [TestCase("C09")]
    public static Task C09_DeviceKeyApiRejectsInvalidArguments()
    {
        var coordinator = new DeviceOperationCoordinator();
        Check.Throws<ArgumentException>(
            () => coordinator.EnqueueByDeviceKeyAsync("  ", () => Task.CompletedTask),
            "blank device key is rejected");
        Check.Throws<ArgumentException>(
            () => coordinator.IsBusyByDeviceKey("  "),
            "blank device key is rejected by IsBusyByDeviceKey");
        Check.Throws<ArgumentNullException>(
            () => coordinator.EnqueueByDeviceKeyAsync("device-key-d", (Func<Task>)null!),
            "null operation is rejected");
        return Task.CompletedTask;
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

    private static async Task WaitUntilIdleByDeviceKeyAsync(DeviceOperationCoordinator coordinator, string deviceKey)
    {
        for (var attempt = 0; attempt < 50 && coordinator.IsBusyByDeviceKey(deviceKey); attempt++)
            await Task.Delay(10);
        Check.True(!coordinator.IsBusyByDeviceKey(deviceKey), "idle device key is removed from the queue map");
    }
}
