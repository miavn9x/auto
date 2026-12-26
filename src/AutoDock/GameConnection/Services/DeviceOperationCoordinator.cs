namespace AutoDock.GameConnection.Services;

/// <summary>
/// Runs operations that touch ADB, the game, or an emulator one at a time per key.
/// Serial queues serialize operations for one ADB serial; device-key queues serialize operations
/// for one stable saved-device key, including operations started while no ADB serial is available.
/// Operations for different serials or device keys can run concurrently; a failed or canceled
/// operation does not block later work in the same queue.
/// </summary>
public sealed class DeviceOperationCoordinator
{
    private readonly object sync = new();
    private readonly Dictionary<string, Task> serialTails = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Task> deviceKeyTails = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Checks whether the queue for one ADB serial is busy.</summary>
    public bool IsBusy(string serial)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serial);
        return IsBusyCore(serialTails, serial.Trim());
    }

    /// <summary>Checks whether the queue for one stable device key is busy.</summary>
    public bool IsBusyByDeviceKey(string deviceKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceKey);
        return IsBusyCore(deviceKeyTails, deviceKey.Trim());
    }

    /// <summary>Queues an operation for one ADB serial.</summary>
    public Task EnqueueAsync(
        string serial,
        Func<Task> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        return EnqueueAsync(
            serial,
            async () =>
            {
                await operation();
                return true;
            },
            cancellationToken);
    }

    /// <summary>Queues an operation for one ADB serial.</summary>
    public Task<T> EnqueueAsync<T>(
        string serial,
        Func<Task<T>> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serial);
        ArgumentNullException.ThrowIfNull(operation);
        return EnqueueCoreAsync(serialTails, serial.Trim(), operation, cancellationToken);
    }

    /// <summary>Queues an operation for one stable device key when no ADB serial is available.</summary>
    public Task EnqueueByDeviceKeyAsync(
        string deviceKey,
        Func<Task> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        return EnqueueByDeviceKeyAsync(
            deviceKey,
            async () =>
            {
                await operation();
                return true;
            },
            cancellationToken);
    }

    /// <summary>Queues an operation for one stable device key when no ADB serial is available.</summary>
    public Task<T> EnqueueByDeviceKeyAsync<T>(
        string deviceKey,
        Func<Task<T>> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceKey);
        ArgumentNullException.ThrowIfNull(operation);
        return EnqueueCoreAsync(deviceKeyTails, deviceKey.Trim(), operation, cancellationToken);
    }

    private bool IsBusyCore(Dictionary<string, Task> tails, string key)
    {
        lock (sync) return tails.ContainsKey(key);
    }

    private Task<T> EnqueueCoreAsync<T>(
        Dictionary<string, Task> tails,
        string key,
        Func<Task<T>> operation,
        CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task previous;
        lock (sync)
        {
            previous = tails.TryGetValue(key, out var tail) ? tail : Task.CompletedTask;
            tails[key] = completion.Task;
        }

        _ = completion.Task.ContinueWith(
            completed => RemoveTail(tails, key, completed),
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
        _ = RunAfterAsync(previous, operation, cancellationToken, completion);
        return completion.Task;
    }

    private void RemoveTail(Dictionary<string, Task> tails, string key, Task completed)
    {
        lock (sync)
        {
            if (tails.TryGetValue(key, out var tail) && ReferenceEquals(tail, completed))
                tails.Remove(key);
        }
    }

    private static async Task RunAfterAsync<T>(
        Task previous,
        Func<Task<T>> operation,
        CancellationToken cancellationToken,
        TaskCompletionSource<T> completion)
    {
        try
        {
            try
            {
                // Preserve the caller's synchronization context so UI callers can update controls after each operation.
                await previous;
            }
            catch
            {
                // A failed or canceled operation must not stop later operations queued for the same key.
            }

            cancellationToken.ThrowIfCancellationRequested();
            var result = await operation();
            completion.TrySetResult(result);
        }
        catch (OperationCanceledException ex)
        {
            completion.TrySetCanceled(ex.CancellationToken);
        }
        catch (Exception ex)
        {
            completion.TrySetException(ex);
        }
    }
}
