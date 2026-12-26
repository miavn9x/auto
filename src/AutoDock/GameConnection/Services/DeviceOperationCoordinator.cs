namespace AutoDock.GameConnection.Services;

/// <summary>
/// Runs operations that touch ADB or the game one at a time per device serial.
/// Operations for different serials can run concurrently; a failed operation does not block later work.
/// </summary>
public sealed class DeviceOperationCoordinator
{
    private readonly object sync = new();
    private readonly Dictionary<string, Task> tails = new(StringComparer.OrdinalIgnoreCase);

    public bool IsBusy(string serial)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serial);
        lock (sync) return tails.ContainsKey(serial.Trim());
    }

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

    public Task<T> EnqueueAsync<T>(
        string serial,
        Func<Task<T>> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serial);
        ArgumentNullException.ThrowIfNull(operation);

        var key = serial.Trim();
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task previous;
        lock (sync)
        {
            previous = tails.TryGetValue(key, out var tail) ? tail : Task.CompletedTask;
            tails[key] = completion.Task;
        }

        _ = completion.Task.ContinueWith(
            completed => RemoveTail(key, completed),
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
        _ = RunAfterAsync(previous, operation, cancellationToken, completion);
        return completion.Task;
    }

    private void RemoveTail(string serial, Task completed)
    {
        lock (sync)
        {
            if (tails.TryGetValue(serial, out var tail) && ReferenceEquals(tail, completed))
                tails.Remove(serial);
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
                // A failed or canceled operation must not stop later operations queued for the same device.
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
