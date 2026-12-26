using System.Globalization;

namespace AutoDock.EmulatorControl.Services;

/// <summary>
/// Runs emulator startup pipelines one at a time in FIFO order.
/// Emits structured log entries (queued/waiting/running/finished with durations and queue state)
/// through the optional log callback; callbacks run off the UI thread, so the UI sink must marshal when needed.
/// </summary>
public sealed class EmulatorStartupQueue
{
    private readonly EmulatorStartupOptions options;
    private readonly Func<TimeSpan, CancellationToken, Task> delayAsync;
    private readonly TimeProvider timeProvider;
    private readonly Action<EmulatorStartupLogEntry>? log;
    private readonly object gate = new();
    private readonly Queue<StartupJob> pending = new();
    private readonly Dictionary<string, StartupJob> activeJobs = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim signal = new(0);
    private long? lastEmulatorStartTimestamp;
    private StartupJob? currentJob;

    public EmulatorStartupQueue(
        EmulatorStartupOptions? options = null,
        Func<TimeSpan, CancellationToken, Task>? delayAsync = null,
        TimeProvider? timeProvider = null,
        Action<EmulatorStartupLogEntry>? log = null)
    {
        this.options = options ?? EmulatorStartupOptions.Default;
        ValidateOptions(this.options);
        this.delayAsync = delayAsync ?? ((delay, cancellationToken) => Task.Delay(delay, cancellationToken));
        this.timeProvider = timeProvider ?? TimeProvider.System;
        this.log = log;
        _ = Task.Run(WorkerLoopAsync);
    }

    public int ActiveCount
    {
        get
        {
            lock (gate) return activeJobs.Values.Count(job => !job.Completed);
        }
    }

    /// <summary>
    /// Adds a job to the FIFO queue. An already queued/running job with the same normalized device key is reused.
    /// Cancellation returns a Canceled result instead of throwing.
    /// </summary>
    public Task<EmulatorStartupResult> EnqueueAsync(
        EmulatorStartupRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.DeviceKey))
            throw new ArgumentException("DeviceKey không được để trống.", nameof(request));

        if (request.StartEmulatorAsync is null && request.StartGameAsync is null)
            throw new ArgumentException("Cần ít nhất một bước StartEmulatorAsync hoặc StartGameAsync.", nameof(request));

        if (request.StartGameAsync is not null && request.IsAdbOnlineAsync is null)
            throw new ArgumentException("StartGameAsync cần IsAdbOnlineAsync để chờ ADB online.", nameof(request));

        var key = request.DeviceKey.Trim();
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromResult(new EmulatorStartupResult(
                key,
                EmulatorStartupOutcome.Canceled,
                null,
                "Đã hủy trước khi vào hàng đợi."));
        }

        var normalizedRequest = request with { DeviceKey = key };
        StartupJob? job = null;
        Task<EmulatorStartupResult>? existingTask = null;
        EmulatorStartupLogEntry? logEntry = null;

        lock (gate)
        {
            if (activeJobs.TryGetValue(key, out var existing))
            {
                if (!existing.Completed)
                {
                    existingTask = existing.Completion.Task;
                    var position = GetPositionOfLocked(existing);
                    logEntry = CreateLogLocked(
                        existing.DeviceKey,
                        EmulatorStartupEventKind.Deduplicated,
                        null,
                        null,
                        position,
                        $"Thiết bị {existing.DeviceKey} đã có trong hàng đợi/đang xử lý; dùng chung tiến trình (không xếp trùng). {QueueStateTextLocked()}");
                }
                else
                {
                    activeJobs.Remove(key);
                }
            }

            if (existingTask is null)
            {
                var ahead = CountPendingLocked() + (currentJob is not null && !currentJob.Completed ? 1 : 0);
                var position = ahead + 1;
                job = new StartupJob(normalizedRequest, key)
                {
                    EnqueuedTimestamp = timeProvider.GetTimestamp()
                };
                activeJobs[key] = job;
                pending.Enqueue(job);
                var waitingText = position == 1
                    ? $"vị trí 1 (bắt đầu khi worker rảnh). {QueueStateTextLocked()}"
                    : $"vị trí chờ thứ {position} (còn {ahead} job phía trước). {QueueStateTextLocked()}";
                logEntry = CreateLogLocked(
                    key,
                    EmulatorStartupEventKind.Queued,
                    null,
                    null,
                    position,
                    $"Xếp hàng khởi động {key}: {waitingText}");
            }
        }

        if (logEntry is not null) EmitLog(logEntry);
        if (existingTask is not null) return existingTask;

        if (cancellationToken.CanBeCanceled)
        {
            job!.Registration = cancellationToken.Register(() => CancelJob(job));
        }

        signal.Release();
        return job!.Completion.Task;
    }

    public bool IsActive(string deviceKey)
    {
        if (string.IsNullOrWhiteSpace(deviceKey)) return false;
        lock (gate)
        {
            return activeJobs.TryGetValue(deviceKey.Trim(), out var job) && !job.Completed;
        }
    }

    /// <summary>Cancels a queued or running job by device key.</summary>
    public bool Cancel(string deviceKey)
    {
        if (string.IsNullOrWhiteSpace(deviceKey)) return false;
        StartupJob? job;
        lock (gate)
        {
            if (!activeJobs.TryGetValue(deviceKey.Trim(), out job) || job.Completed) return false;
        }

        return CancelJob(job);
    }

    /// <summary>Cancels all queued and running jobs; returns how many jobs were canceled.</summary>
    public int CancelAll()
    {
        List<StartupJob> jobs;
        lock (gate)
        {
            jobs = activeJobs.Values.Where(job => !job.Completed).Distinct().ToList();
        }

        var canceled = 0;
        foreach (var job in jobs)
        {
            if (CancelJob(job)) canceled++;
        }
        return canceled;
    }

    private async Task WorkerLoopAsync()
    {
        while (true)
        {
            await signal.WaitAsync().ConfigureAwait(false);

            StartupJob? job = null;
            List<StartupJob>? discarded = null;
            lock (gate)
            {
                while (pending.Count > 0)
                {
                    var candidate = pending.Dequeue();
                    if (candidate.Completed)
                    {
                        discarded ??= [];
                        discarded.Add(candidate);
                        continue;
                    }

                    job = candidate;
                    currentJob = job;
                    break;
                }
            }

            if (discarded is not null)
            {
                foreach (var item in discarded) DisposeJob(item);
            }

            if (job is not null)
            {
                await ProcessJobAsync(job).ConfigureAwait(false);
            }
        }
    }

    private async Task ProcessJobAsync(StartupJob job)
    {
        var token = job.Cancellation.Token;
        var request = job.Request;
        var stage = request.StartEmulatorAsync is not null
            ? EmulatorStartupStage.StartEmulator
            : EmulatorStartupStage.WaitForAdbOnline;

        try
        {
            token.ThrowIfCancellationRequested();

            if (request.StartEmulatorAsync is not null)
            {
                var spacingWaitStart = timeProvider.GetTimestamp();
                await WaitForEmulatorSpacingAsync(job, token).ConfigureAwait(false);
                var spacingWaited = timeProvider.GetElapsedTime(spacingWaitStart);
                lock (gate)
                {
                    if (job.Completed) return;
                    job.Started = true;
                    lastEmulatorStartTimestamp = timeProvider.GetTimestamp();
                }

                var queuedWaited = timeProvider.GetElapsedTime(job.EnqueuedTimestamp);
                EmitLog(CreateLog(
                    job.DeviceKey,
                    EmulatorStartupEventKind.StageStarted,
                    EmulatorStartupStage.StartEmulator,
                    spacingWaited > TimeSpan.Zero ? spacingWaited : null,
                    $"Bắt đầu mở giả lập {job.DeviceKey} (đã chờ trong hàng đợi {FormatDuration(queuedWaited)})."));

                var emulatorStartedAt = timeProvider.GetTimestamp();
                var emulatorStep = await InvokeStepAsync(request.StartEmulatorAsync, options.StartEmulatorTimeout, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if (!emulatorStep.Succeeded)
                {
                    CompleteJob(job, new EmulatorStartupResult(
                        job.DeviceKey,
                        EmulatorStartupOutcome.Failed,
                        EmulatorStartupStage.StartEmulator,
                        string.IsNullOrWhiteSpace(emulatorStep.Message)
                            ? "Không gửi được lệnh mở giả lập."
                            : emulatorStep.Message));
                    return;
                }

                var emulatorElapsed = timeProvider.GetElapsedTime(emulatorStartedAt);
                EmitLog(CreateLog(
                    job.DeviceKey,
                    EmulatorStartupEventKind.StageCompleted,
                    EmulatorStartupStage.StartEmulator,
                    emulatorElapsed,
                    $"Đã gửi lệnh mở giả lập {job.DeviceKey} sau {FormatDuration(emulatorElapsed)}."));
            }
            else
            {
                lock (gate)
                {
                    if (job.Completed) return;
                    job.Started = true;
                }
            }

            if (request.StartGameAsync is not null)
            {
                stage = EmulatorStartupStage.WaitForAdbOnline;
                var adbWaitStart = timeProvider.GetTimestamp();
                EmitLog(CreateLog(
                    job.DeviceKey,
                    EmulatorStartupEventKind.Waiting,
                    EmulatorStartupStage.WaitForAdbOnline,
                    options.AdbOnlineTimeout,
                    $"Đang chờ ADB online cho {job.DeviceKey}: tối đa {FormatDuration(options.AdbOnlineTimeout)}, kiểm tra mỗi {FormatDuration(options.AdbPollInterval)}."));

                var online = await WaitForAdbOnlineAsync(request.IsAdbOnlineAsync!, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                var adbElapsed = timeProvider.GetElapsedTime(adbWaitStart);
                if (!online)
                {
                    var seconds = options.AdbOnlineTimeout.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);
                    CompleteJob(job, new EmulatorStartupResult(
                        job.DeviceKey,
                        EmulatorStartupOutcome.TimedOut,
                        EmulatorStartupStage.WaitForAdbOnline,
                        $"ADB không online trong {seconds} giây; hủy bước mở game cho thiết bị này."));
                    return;
                }

                EmitLog(CreateLog(
                    job.DeviceKey,
                    EmulatorStartupEventKind.StageCompleted,
                    EmulatorStartupStage.WaitForAdbOnline,
                    adbElapsed,
                    $"ADB online cho {job.DeviceKey} sau {FormatDuration(adbElapsed)}."));

                stage = EmulatorStartupStage.StartGame;
                if (options.GameStartDelayAfterAdbOnline > TimeSpan.Zero)
                {
                    EmitLog(CreateLog(
                        job.DeviceKey,
                        EmulatorStartupEventKind.Waiting,
                        EmulatorStartupStage.StartGame,
                        options.GameStartDelayAfterAdbOnline,
                        $"ADB đã online cho {job.DeviceKey}; chờ thêm {FormatDuration(options.GameStartDelayAfterAdbOnline)} trước khi mở game."));
                    var warmupStart = timeProvider.GetTimestamp();
                    await delayAsync(options.GameStartDelayAfterAdbOnline, token).ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    var warmupElapsed = timeProvider.GetElapsedTime(warmupStart);
                    EmitLog(CreateLog(
                        job.DeviceKey,
                        EmulatorStartupEventKind.StageStarted,
                        EmulatorStartupStage.StartGame,
                        warmupElapsed,
                        $"Bắt đầu mở game {job.DeviceKey} sau warm-up {FormatDuration(warmupElapsed)} (đã chờ tổng {FormatDuration(timeProvider.GetElapsedTime(job.EnqueuedTimestamp))})."));
                }
                else
                {
                    EmitLog(CreateLog(
                        job.DeviceKey,
                        EmulatorStartupEventKind.StageStarted,
                        EmulatorStartupStage.StartGame,
                        null,
                        $"Bắt đầu mở game {job.DeviceKey}."));
                }

                var gameStartedAt = timeProvider.GetTimestamp();
                var gameStep = await InvokeStepAsync(request.StartGameAsync, options.StartGameTimeout, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if (!gameStep.Succeeded)
                {
                    CompleteJob(job, new EmulatorStartupResult(
                        job.DeviceKey,
                        EmulatorStartupOutcome.Failed,
                        EmulatorStartupStage.StartGame,
                        string.IsNullOrWhiteSpace(gameStep.Message)
                            ? "Không mở được game."
                            : gameStep.Message));
                    return;
                }

                var gameElapsed = timeProvider.GetElapsedTime(gameStartedAt);
                EmitLog(CreateLog(
                    job.DeviceKey,
                    EmulatorStartupEventKind.StageCompleted,
                    EmulatorStartupStage.StartGame,
                    gameElapsed,
                    $"Đã gửi lệnh mở game {job.DeviceKey} sau {FormatDuration(gameElapsed)}."));
            }

            CompleteJob(job, new EmulatorStartupResult(
                job.DeviceKey,
                EmulatorStartupOutcome.Completed,
                null,
                "Khởi động xong."));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            CompleteJob(job, new EmulatorStartupResult(
                job.DeviceKey,
                EmulatorStartupOutcome.Canceled,
                null,
                "Đã hủy khởi động."));
        }
        catch (TimeoutException)
        {
            CancelQuietly(job.Cancellation);
            var limit = stage == EmulatorStartupStage.StartGame
                ? options.StartGameTimeout
                : options.StartEmulatorTimeout;
            CompleteJob(job, new EmulatorStartupResult(
                job.DeviceKey,
                EmulatorStartupOutcome.TimedOut,
                stage,
                $"Bước {StageName(stage)} quá hạn {FormatDuration(limit)}; nhả hàng đợi cho tiến trình kế tiếp."));
        }
        catch (Exception ex)
        {
            CompleteJob(job, new EmulatorStartupResult(
                job.DeviceKey,
                EmulatorStartupOutcome.Failed,
                stage,
                ex.Message));
        }
        finally
        {
            DisposeJob(job);
        }
    }

    private async Task WaitForEmulatorSpacingAsync(StartupJob job, CancellationToken cancellationToken)
    {
        long? lastStart;
        lock (gate) lastStart = lastEmulatorStartTimestamp;
        if (lastStart is null) return;

        var elapsed = timeProvider.GetElapsedTime(lastStart.Value);
        var remaining = options.EmulatorSpacing - elapsed;
        if (remaining <= TimeSpan.Zero) return;

        EmitLog(CreateLog(
            job.DeviceKey,
            EmulatorStartupEventKind.Waiting,
            EmulatorStartupStage.StartEmulator,
            remaining,
            $"Đang chờ {FormatDuration(remaining)} để giữ khoảng cách {FormatDuration(options.EmulatorSpacing)} giữa các lần bắt đầu mở giả lập trước khi mở {job.DeviceKey}."));
        await delayAsync(remaining, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task<bool> WaitForAdbOnlineAsync(
        Func<CancellationToken, Task<bool>> isAdbOnlineAsync,
        CancellationToken cancellationToken)
    {
        var remaining = options.AdbOnlineTimeout;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var probe = isAdbOnlineAsync(cancellationToken)
                ?? throw new InvalidOperationException("Callback kiểm tra ADB trả về task null.");
            bool online;
            try
            {
                var probeBudget = remaining > TimeSpan.Zero ? remaining : TimeSpan.FromMilliseconds(1);
                online = await probe.WaitAsync(probeBudget, cancellationToken).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                return false;
            }
            if (online) return true;

            if (remaining <= TimeSpan.Zero) return false;
            var wait = options.AdbPollInterval < remaining ? options.AdbPollInterval : remaining;
            await delayAsync(wait, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            remaining -= wait;
        }
    }

    private static async Task<EmulatorStartupStepResult> InvokeStepAsync(
        Func<CancellationToken, Task<EmulatorStartupStepResult>> action,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var task = action(cancellationToken)
            ?? throw new InvalidOperationException("Callback khởi động trả về task null.");
        var result = await task.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
        return result ?? throw new InvalidOperationException("Callback khởi động trả về kết quả null.");
    }

    private static string StageName(EmulatorStartupStage stage) => stage switch
    {
        EmulatorStartupStage.StartEmulator => "mở giả lập",
        EmulatorStartupStage.WaitForAdbOnline => "chờ ADB online",
        EmulatorStartupStage.StartGame => "mở game",
        _ => stage.ToString()
    };

    private bool CancelJob(StartupJob job)
    {
        bool wasQueued;
        lock (gate)
        {
            if (job.Completed) return false;
            wasQueued = !job.Started;
        }

        CancelQuietly(job.Cancellation);
        if (wasQueued)
        {
            CompleteJob(job, new EmulatorStartupResult(
                job.DeviceKey,
                EmulatorStartupOutcome.Canceled,
                null,
                "Đã hủy khỏi hàng đợi."));
        }

        return true;
    }

    private void CompleteJob(StartupJob job, EmulatorStartupResult result)
    {
        var shouldComplete = false;
        string queueStatus;
        var remainingWaiting = 0;
        var idle = false;
        lock (gate)
        {
            if (!job.Completed)
            {
                job.Completed = true;
                RemoveActiveJob(job);
                if (ReferenceEquals(currentJob, job)) currentJob = null;
                shouldComplete = true;
            }

            remainingWaiting = CountPendingLocked();
            var running = currentJob is not null && !currentJob.Completed ? currentJob : null;
            idle = running is null && remainingWaiting == 0;
            queueStatus = running is not null
                ? $"Đang xử lý: {running.DeviceKey}; còn {remainingWaiting} job đang chờ."
                : remainingWaiting > 0
                    ? $"Còn {remainingWaiting} job đang chờ."
                    : "Hàng đợi trống, tiến trình kế tiếp có thể chạy.";
        }

        if (!shouldComplete) return;
        job.Completion.TrySetResult(result);

        var elapsed = timeProvider.GetElapsedTime(job.EnqueuedTimestamp);
        var kind = result.Outcome switch
        {
            EmulatorStartupOutcome.Completed => EmulatorStartupEventKind.Completed,
            EmulatorStartupOutcome.TimedOut => EmulatorStartupEventKind.TimedOut,
            EmulatorStartupOutcome.Canceled => EmulatorStartupEventKind.Canceled,
            _ => EmulatorStartupEventKind.Failed
        };
        EmitLog(CreateLog(
            job.DeviceKey,
            kind,
            result.FailedStage,
            elapsed,
            $"{result.Message} (tổng thời gian từ lúc xếp hàng: {FormatDuration(elapsed)}; {queueStatus})"));

        if (idle)
        {
            EmitLog(CreateLog(
                job.DeviceKey,
                EmulatorStartupEventKind.QueueIdle,
                null,
                elapsed,
                "Hàng đợi khởi động trống; tiến trình kế tiếp có thể chạy."));
        }
    }

    private void RemoveActiveJob(StartupJob job)
    {
        if (activeJobs.TryGetValue(job.DeviceKey, out var current) && ReferenceEquals(current, job))
        {
            activeJobs.Remove(job.DeviceKey);
        }
    }

    private static void DisposeJob(StartupJob job)
    {
        try { job.Registration.Dispose(); }
        catch (ObjectDisposedException) { }
        job.Cancellation.Dispose();
    }

    private static void CancelQuietly(CancellationTokenSource source)
    {
        try { source.Cancel(); }
        catch (ObjectDisposedException) { }
        catch (AggregateException) { }
    }

    private void EmitLog(EmulatorStartupLogEntry entry)
    {
        if (log is null) return;
        try
        {
            log(entry);
        }
        catch (Exception)
        {
            // Logging must never break the startup queue.
        }
    }

    private EmulatorStartupLogEntry CreateLog(
        string deviceKey,
        EmulatorStartupEventKind kind,
        EmulatorStartupStage? stage,
        TimeSpan? waitDuration,
        string message,
        int position = 0)
    {
        return new EmulatorStartupLogEntry(
            timeProvider.GetUtcNow(),
            deviceKey,
            kind,
            stage,
            waitDuration,
            position,
            message);
    }

    private EmulatorStartupLogEntry CreateLogLocked(
        string deviceKey,
        EmulatorStartupEventKind kind,
        EmulatorStartupStage? stage,
        TimeSpan? waitDuration,
        int position,
        string message)
    {
        return CreateLog(deviceKey, kind, stage, waitDuration, message, position);
    }

    private int CountPendingLocked()
    {
        var count = 0;
        foreach (var item in pending)
        {
            if (!item.Completed) count++;
        }
        return count;
    }

    private int GetPositionOfLocked(StartupJob job)
    {
        if (ReferenceEquals(job, currentJob) && !job.Completed) return 1;
        var position = currentJob is not null && !currentJob.Completed ? 2 : 1;
        foreach (var item in pending)
        {
            if (item.Completed) continue;
            if (ReferenceEquals(item, job)) return position;
            position++;
        }
        return 1;
    }

    private string QueueStateTextLocked()
    {
        var waiting = CountPendingLocked();
        if (currentJob is not null && !currentJob.Completed)
        {
            return $"Đang xử lý: {currentJob.DeviceKey}; còn {waiting} job đang chờ.";
        }
        return waiting > 0 ? $"Còn {waiting} job đang chờ." : "Hàng đợi trống.";
    }

    private static string FormatDuration(TimeSpan duration)
    {
        return $"{duration.TotalSeconds.ToString("0.##", CultureInfo.InvariantCulture)} giây";
    }

    private static void ValidateOptions(EmulatorStartupOptions options)
    {
        if (options.EmulatorSpacing < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(options), "EmulatorSpacing không được âm.");
        if (options.GameStartDelayAfterAdbOnline < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(options), "GameStartDelayAfterAdbOnline không được âm.");
        if (options.AdbOnlineTimeout < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(options), "AdbOnlineTimeout không được âm.");
        if (options.AdbPollInterval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(options), "AdbPollInterval phải lớn hơn 0.");
        if (options.StartEmulatorTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(options), "StartEmulatorTimeout phải lớn hơn 0.");
        if (options.StartGameTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(options), "StartGameTimeout phải lớn hơn 0.");
    }

    private sealed class StartupJob(EmulatorStartupRequest request, string deviceKey)
    {
        public EmulatorStartupRequest Request { get; } = request;
        public string DeviceKey { get; } = deviceKey;
        public CancellationTokenSource Cancellation { get; } = new();
        public CancellationTokenRegistration Registration { get; set; }
        public TaskCompletionSource<EmulatorStartupResult> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        public long EnqueuedTimestamp { get; set; }
        public bool Started { get; set; }
        public bool Completed { get; set; }
    }
}
