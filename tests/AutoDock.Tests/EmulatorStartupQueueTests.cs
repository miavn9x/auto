using AutoDock.EmulatorControl.Services;

namespace AutoDock.Tests;

internal static class EmulatorStartupQueueTests
{
    [TestCase("Q01")]
    public static void Q01_DefaultTimingsAndValidation()
    {
        var defaults = EmulatorStartupOptions.Default;
        Check.Equal(TimeSpan.FromSeconds(20), defaults.EmulatorSpacing, "default emulator spacing");
        Check.Equal(TimeSpan.FromSeconds(15), defaults.GameStartDelayAfterAdbOnline, "default game delay after ADB online");
        Check.Equal(TimeSpan.FromSeconds(120), defaults.AdbOnlineTimeout, "default ADB online timeout");
        Check.True(defaults.AdbPollInterval > TimeSpan.Zero, "default poll interval is positive");
        Check.True(defaults.StartEmulatorTimeout > TimeSpan.Zero, "default emulator callback timeout is positive");
        Check.True(defaults.StartGameTimeout > TimeSpan.Zero, "default game callback timeout is positive");

        Check.Throws<ArgumentOutOfRangeException>(
            () => { _ = new EmulatorStartupQueue(new EmulatorStartupOptions { EmulatorSpacing = TimeSpan.FromSeconds(-1) }); },
            "negative emulator spacing rejected");
        Check.Throws<ArgumentOutOfRangeException>(
            () => { _ = new EmulatorStartupQueue(new EmulatorStartupOptions { GameStartDelayAfterAdbOnline = TimeSpan.FromSeconds(-1) }); },
            "negative game delay rejected");
        Check.Throws<ArgumentOutOfRangeException>(
            () => { _ = new EmulatorStartupQueue(new EmulatorStartupOptions { AdbOnlineTimeout = TimeSpan.FromSeconds(-1) }); },
            "negative ADB timeout rejected");
        Check.Throws<ArgumentOutOfRangeException>(
            () => { _ = new EmulatorStartupQueue(new EmulatorStartupOptions { AdbPollInterval = TimeSpan.Zero }); },
            "zero poll interval rejected");
        Check.Throws<ArgumentOutOfRangeException>(
            () => { _ = new EmulatorStartupQueue(new EmulatorStartupOptions { StartEmulatorTimeout = TimeSpan.Zero }); },
            "zero emulator timeout rejected");
        Check.Throws<ArgumentOutOfRangeException>(
            () => { _ = new EmulatorStartupQueue(new EmulatorStartupOptions { StartGameTimeout = TimeSpan.FromSeconds(-1) }); },
            "negative game timeout rejected");

        var queue = new EmulatorStartupQueue();
        Check.Throws<ArgumentNullException>(
            () => { _ = queue.EnqueueAsync(null!); },
            "null request rejected");
        Check.Throws<ArgumentException>(
            () => { _ = queue.EnqueueAsync(new EmulatorStartupRequest("   ")); },
            "blank device key rejected");
        Check.Throws<ArgumentException>(
            () => { _ = queue.EnqueueAsync(new EmulatorStartupRequest("dev")); },
            "request with no callback rejected");
        Check.Throws<ArgumentException>(
            () => { _ = queue.EnqueueAsync(new EmulatorStartupRequest("dev", StartGameAsync: _ => Task.FromResult(EmulatorStartupStepResult.Success()))); },
            "game step without ADB probe rejected");
    }

    [TestCase("Q02")]
    public static async Task Q02_FifoAndSinglePipelineAtATime()
    {
        var queue = new EmulatorStartupQueue(new EmulatorStartupOptions { EmulatorSpacing = TimeSpan.Zero });
        var events = new List<string>();
        var releaseFirst = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var first = queue.EnqueueAsync(new EmulatorStartupRequest(
            "dev-a",
            StartEmulatorAsync: async ct =>
            {
                lock (events) events.Add("start-a");
                firstStarted.TrySetResult(true);
                await releaseFirst.Task.WaitAsync(ct);
                lock (events) events.Add("end-a");
                return EmulatorStartupStepResult.Success();
            }));
        await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

        var second = queue.EnqueueAsync(new EmulatorStartupRequest(
            "dev-b",
            StartEmulatorAsync: _ =>
            {
                lock (events) events.Add("start-b");
                return Task.FromResult(EmulatorStartupStepResult.Success());
            }));

        await Task.Delay(50);
        lock (events) Check.Sequence(new[] { "start-a" }, events, "second job waits for first pipeline");
        Check.True(queue.IsActive("dev-a"), "first job active");
        Check.True(queue.IsActive("dev-b"), "second job active while queued");
        Check.Equal(2, queue.ActiveCount, "two active jobs");

        releaseFirst.SetResult(true);
        var results = await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(2));
        Check.True(results[0].Succeeded && results[1].Succeeded, "both jobs completed");
        lock (events) Check.Sequence(new[] { "start-a", "end-a", "start-b" }, events, "FIFO completion order");
        Check.Equal(0, queue.ActiveCount, "queue becomes idle");
    }

    [TestCase("Q03")]
    public static async Task Q03_DeduplicatesByNormalizedDeviceKey()
    {
        var queue = new EmulatorStartupQueue(new EmulatorStartupOptions { EmulatorSpacing = TimeSpan.Zero });
        var callCount = 0;
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var first = queue.EnqueueAsync(new EmulatorStartupRequest(
            " Emu_One ",
            StartEmulatorAsync: async _ =>
            {
                Interlocked.Increment(ref callCount);
                started.TrySetResult(true);
                await release.Task;
                return EmulatorStartupStepResult.Success();
            }));
        await started.Task.WaitAsync(TimeSpan.FromSeconds(2));

        var duplicate = queue.EnqueueAsync(new EmulatorStartupRequest(
            "emu_one",
            StartEmulatorAsync: _ =>
            {
                Interlocked.Increment(ref callCount);
                return Task.FromResult(EmulatorStartupStepResult.Success());
            }));

        Check.True(ReferenceEquals(first, duplicate), "duplicate key returns the same completion task");
        Check.True(queue.IsActive("EMU_ONE"), "lookup by normalized key");
        release.SetResult(true);
        var results = await Task.WhenAll(first, duplicate).WaitAsync(TimeSpan.FromSeconds(2));
        Check.True(results.All(result => result.Succeeded), "deduplicated job succeeds");
        Check.Equal(1, callCount, "duplicate request callback does not run twice");

        var afterCompletion = await queue.EnqueueAsync(new EmulatorStartupRequest(
            "emu_one",
            StartEmulatorAsync: _ =>
            {
                Interlocked.Increment(ref callCount);
                return Task.FromResult(EmulatorStartupStepResult.Success());
            })).WaitAsync(TimeSpan.FromSeconds(2));
        Check.True(afterCompletion.Succeeded, "key can be enqueued again after completion");
        Check.Equal(2, callCount, "new job after completion runs normally");
    }

    [TestCase("Q04")]
    public static async Task Q04_CancelQueuedJobByDeviceKey()
    {
        var queue = new EmulatorStartupQueue(new EmulatorStartupOptions { EmulatorSpacing = TimeSpan.Zero });
        var releaseFirst = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondCalled = false;

        var first = queue.EnqueueAsync(new EmulatorStartupRequest(
            "dev-a",
            StartEmulatorAsync: async _ =>
            {
                firstStarted.TrySetResult(true);
                await releaseFirst.Task;
                return EmulatorStartupStepResult.Success();
            }));
        await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

        var second = queue.EnqueueAsync(new EmulatorStartupRequest(
            "dev-b",
            StartEmulatorAsync: _ =>
            {
                secondCalled = true;
                return Task.FromResult(EmulatorStartupStepResult.Success());
            }));

        Check.True(queue.IsActive("dev-b"), "queued job active before cancel");
        Check.True(queue.Cancel("DEV-B"), "cancel by normalized key succeeds");
        var canceled = await second.WaitAsync(TimeSpan.FromSeconds(2));
        Check.Equal(EmulatorStartupOutcome.Canceled, canceled.Outcome, "queued job result is canceled");
        Check.Null(canceled.FailedStage, "queued cancellation has no failed stage");
        Check.True(!secondCalled, "canceled queued job callback never runs");
        Check.True(!queue.Cancel("dev-b"), "second cancel returns false");
        Check.True(!queue.Cancel("missing"), "unknown key cancel returns false");
        Check.True(!queue.Cancel("   "), "blank key cancel returns false");
        Check.True(queue.IsActive("dev-a"), "running job remains active");
        Check.True(!queue.IsActive("dev-b"), "canceled job is not active");
        Check.Equal(1, queue.ActiveCount, "only running job remains active");

        releaseFirst.SetResult(true);
        var firstResult = await first.WaitAsync(TimeSpan.FromSeconds(2));
        Check.True(firstResult.Succeeded, "running job still completes");
        await Task.Delay(30);
        Check.Equal(0, queue.ActiveCount, "queue idle after running job completes");
    }

    [TestCase("Q05")]
    public static async Task Q05_CancelRunningJobCancelsTokenAndReleasesQueue()
    {
        var queue = new EmulatorStartupQueue(new EmulatorStartupOptions { EmulatorSpacing = TimeSpan.Zero });
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var tokenCanceled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var nextRan = false;

        var running = queue.EnqueueAsync(new EmulatorStartupRequest(
            "dev-a",
            StartEmulatorAsync: async ct =>
            {
                started.TrySetResult(true);
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                    return EmulatorStartupStepResult.Success();
                }
                catch (OperationCanceledException)
                {
                    tokenCanceled.TrySetResult(true);
                    throw;
                }
            }));
        await started.Task.WaitAsync(TimeSpan.FromSeconds(2));

        var next = queue.EnqueueAsync(new EmulatorStartupRequest(
            "dev-b",
            StartEmulatorAsync: _ =>
            {
                nextRan = true;
                return Task.FromResult(EmulatorStartupStepResult.Success());
            }));

        Check.True(queue.Cancel("dev-a"), "cancel running job succeeds");
        var canceled = await running.WaitAsync(TimeSpan.FromSeconds(2));
        Check.Equal(EmulatorStartupOutcome.Canceled, canceled.Outcome, "running job result is canceled");
        Check.True(await tokenCanceled.Task.WaitAsync(TimeSpan.FromSeconds(2)), "callback cancellation token was signaled");
        var nextResult = await next.WaitAsync(TimeSpan.FromSeconds(2));
        Check.True(nextResult.Succeeded, "next job runs after cancellation");
        Check.True(nextRan, "next job callback ran");
    }

    [TestCase("Q06")]
    public static async Task Q06_ExternalCancellationTokenCancelsQueuedAndPreCanceledJobs()
    {
        var queue = new EmulatorStartupQueue(new EmulatorStartupOptions { EmulatorSpacing = TimeSpan.Zero });
        var releaseFirst = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondCalled = false;

        var first = queue.EnqueueAsync(new EmulatorStartupRequest(
            "dev-a",
            StartEmulatorAsync: async _ =>
            {
                firstStarted.TrySetResult(true);
                await releaseFirst.Task;
                return EmulatorStartupStepResult.Success();
            }));
        await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

        using var cts = new CancellationTokenSource();
        var second = queue.EnqueueAsync(
            new EmulatorStartupRequest(
                "dev-b",
                StartEmulatorAsync: _ =>
                {
                    secondCalled = true;
                    return Task.FromResult(EmulatorStartupStepResult.Success());
                }),
            cts.Token);
        cts.Cancel();

        var canceled = await second.WaitAsync(TimeSpan.FromSeconds(2));
        Check.Equal(EmulatorStartupOutcome.Canceled, canceled.Outcome, "external token cancels queued job");
        Check.True(!secondCalled, "cancelled queued job does not run");
        releaseFirst.SetResult(true);
        Check.True((await first.WaitAsync(TimeSpan.FromSeconds(2))).Succeeded, "first job unaffected");

        using var preCanceled = new CancellationTokenSource();
        preCanceled.Cancel();
        var preResult = await queue.EnqueueAsync(
            new EmulatorStartupRequest(
                "dev-pre",
                StartEmulatorAsync: _ => throw new InvalidOperationException("không được chạy")),
            preCanceled.Token).WaitAsync(TimeSpan.FromSeconds(2));
        Check.Equal(EmulatorStartupOutcome.Canceled, preResult.Outcome, "pre-canceled token returns canceled result");
        Check.True(!queue.IsActive("dev-pre"), "pre-canceled job never becomes active");
    }

    [TestCase("Q07")]
    public static async Task Q07_EmulatorStartsAreSpacedByConfiguredDuration()
    {
        var delays = new List<TimeSpan>();
        var queue = new EmulatorStartupQueue(
            new EmulatorStartupOptions { EmulatorSpacing = TimeSpan.FromSeconds(20) },
            (delay, ct) =>
            {
                ct.ThrowIfCancellationRequested();
                lock (delays) delays.Add(delay);
                return Task.CompletedTask;
            });

        var starts = 0;
        Func<CancellationToken, Task<EmulatorStartupStepResult>> start = _ =>
        {
            Interlocked.Increment(ref starts);
            return Task.FromResult(EmulatorStartupStepResult.Success());
        };

        var results = await Task.WhenAll(
            queue.EnqueueAsync(new EmulatorStartupRequest("dev-a", StartEmulatorAsync: start)),
            queue.EnqueueAsync(new EmulatorStartupRequest("dev-b", StartEmulatorAsync: start)),
            queue.EnqueueAsync(new EmulatorStartupRequest("dev-c", StartEmulatorAsync: start)))
            .WaitAsync(TimeSpan.FromSeconds(2));

        Check.True(results.All(result => result.Succeeded), "all emulator jobs succeed");
        Check.Equal(3, starts, "each emulator callback runs once");
        TimeSpan[] recorded;
        lock (delays) recorded = delays.ToArray();
        Check.Equal(2, recorded.Length, "two spacing waits for three emulator starts");
        foreach (var delay in recorded)
        {
            Check.True(delay > TimeSpan.Zero && delay <= TimeSpan.FromSeconds(20), "spacing wait is within configured 20 seconds");
        }
    }

    [TestCase("Q08")]
    public static async Task Q08_WaitsForAdbOnlineThenWaits15SecondsBeforeGame()
    {
        var delays = new List<TimeSpan>();
        var events = new List<string>();
        var probes = 0;
        var options = new EmulatorStartupOptions
        {
            EmulatorSpacing = TimeSpan.Zero,
            GameStartDelayAfterAdbOnline = TimeSpan.FromSeconds(15),
            AdbOnlineTimeout = TimeSpan.FromSeconds(120),
            AdbPollInterval = TimeSpan.FromSeconds(1)
        };
        var queue = new EmulatorStartupQueue(options, (delay, ct) =>
        {
            ct.ThrowIfCancellationRequested();
            lock (delays) delays.Add(delay);
            lock (events) events.Add(delay == TimeSpan.FromSeconds(15) ? "delay-game" : "delay-poll");
            return Task.CompletedTask;
        });

        var result = await queue.EnqueueAsync(new EmulatorStartupRequest(
            "dev-a",
            StartEmulatorAsync: _ =>
            {
                lock (events) events.Add("start-emulator");
                return Task.FromResult(EmulatorStartupStepResult.Success());
            },
            IsAdbOnlineAsync: _ =>
            {
                var count = Interlocked.Increment(ref probes);
                lock (events) events.Add($"probe:{count}");
                return Task.FromResult(count >= 3);
            },
            StartGameAsync: _ =>
            {
                lock (events) events.Add("start-game");
                return Task.FromResult(EmulatorStartupStepResult.Success());
            })).WaitAsync(TimeSpan.FromSeconds(2));

        Check.True(result.Succeeded, "pipeline completed");
        Check.Equal(3, probes, "polls until ADB online");
        lock (events)
        {
            Check.Sequence(
                new[] { "start-emulator", "probe:1", "delay-poll", "probe:2", "delay-poll", "probe:3", "delay-game", "start-game" },
                events,
                "ADB poll order and 15 second wait before game");
        }
        Check.Sequence(
            new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(15) },
            delays,
            "configured poll and game delays");
    }

    [TestCase("Q09")]
    public static async Task Q09_AdbTimeoutReportsTimedOutAndReleasesQueue()
    {
        var delays = new List<TimeSpan>();
        var probes = 0;
        var gameStarts = 0;
        var nextRan = false;
        var options = new EmulatorStartupOptions
        {
            EmulatorSpacing = TimeSpan.Zero,
            GameStartDelayAfterAdbOnline = TimeSpan.FromSeconds(15),
            AdbOnlineTimeout = TimeSpan.FromSeconds(120),
            AdbPollInterval = TimeSpan.FromSeconds(1)
        };
        var queue = new EmulatorStartupQueue(options, (delay, ct) =>
        {
            ct.ThrowIfCancellationRequested();
            lock (delays) delays.Add(delay);
            return Task.CompletedTask;
        });

        var timedOutTask = queue.EnqueueAsync(new EmulatorStartupRequest(
            "dev-a",
            StartEmulatorAsync: _ => Task.FromResult(EmulatorStartupStepResult.Success()),
            IsAdbOnlineAsync: _ =>
            {
                Interlocked.Increment(ref probes);
                return Task.FromResult(false);
            },
            StartGameAsync: _ =>
            {
                Interlocked.Increment(ref gameStarts);
                return Task.FromResult(EmulatorStartupStepResult.Success());
            }));
        var nextTask = queue.EnqueueAsync(new EmulatorStartupRequest(
            "dev-b",
            StartEmulatorAsync: _ =>
            {
                nextRan = true;
                return Task.FromResult(EmulatorStartupStepResult.Success());
            }));

        var timedOut = await timedOutTask.WaitAsync(TimeSpan.FromSeconds(2));
        Check.Equal(EmulatorStartupOutcome.TimedOut, timedOut.Outcome, "ADB wait times out");
        Check.Equal(EmulatorStartupStage.WaitForAdbOnline, timedOut.FailedStage, "timeout stage is WaitForAdbOnline");
        Check.True(timedOut.Message.Contains("120", StringComparison.Ordinal), "timeout message mentions 120 seconds");
        Check.Equal(121, probes, "initial probe plus one probe per second until timeout");
        Check.Equal(120, delays.Count, "120 one-second waits");
        Check.True(delays.All(delay => delay == TimeSpan.FromSeconds(1)), "only poll delays occur on timeout");
        Check.Equal(0, gameStarts, "game callback not called after timeout");
        Check.True(!timedOut.Succeeded, "timed out result is not success");

        var nextResult = await nextTask.WaitAsync(TimeSpan.FromSeconds(2));
        Check.True(nextResult.Succeeded, "next queued instance runs after timeout");
        Check.True(nextRan, "next instance callback ran");
    }

    [TestCase("Q10")]
    public static async Task Q10_FailuresAndExceptionsReportStageAndDoNotBlockQueue()
    {
        var gameCalled = false;
        var queue = new EmulatorStartupQueue(
            new EmulatorStartupOptions
            {
                EmulatorSpacing = TimeSpan.Zero,
                GameStartDelayAfterAdbOnline = TimeSpan.Zero
            },
            (_, _) => Task.CompletedTask);

        var emulatorFailure = await queue.EnqueueAsync(new EmulatorStartupRequest(
            "fail-emulator",
            StartEmulatorAsync: _ => Task.FromResult(EmulatorStartupStepResult.Failed("emulator lỗi")),
            IsAdbOnlineAsync: _ => Task.FromResult(true),
            StartGameAsync: _ =>
            {
                gameCalled = true;
                return Task.FromResult(EmulatorStartupStepResult.Success());
            })).WaitAsync(TimeSpan.FromSeconds(2));
        Check.Equal(EmulatorStartupOutcome.Failed, emulatorFailure.Outcome, "emulator step failure outcome");
        Check.Equal(EmulatorStartupStage.StartEmulator, emulatorFailure.FailedStage, "emulator step failure stage");
        Check.Equal("emulator lỗi", emulatorFailure.Message, "emulator failure message preserved");
        Check.True(!gameCalled, "game does not run after emulator step failure");

        var gameFailure = await queue.EnqueueAsync(new EmulatorStartupRequest(
            "fail-game",
            StartEmulatorAsync: _ => Task.FromResult(EmulatorStartupStepResult.Success()),
            IsAdbOnlineAsync: _ => Task.FromResult(true),
            StartGameAsync: _ => Task.FromResult(EmulatorStartupStepResult.Failed("game lỗi"))))
            .WaitAsync(TimeSpan.FromSeconds(2));
        Check.Equal(EmulatorStartupOutcome.Failed, gameFailure.Outcome, "game step failure outcome");
        Check.Equal(EmulatorStartupStage.StartGame, gameFailure.FailedStage, "game step failure stage");
        Check.Equal("game lỗi", gameFailure.Message, "game failure message preserved");

        var emulatorThrew = await queue.EnqueueAsync(new EmulatorStartupRequest(
            "throw-emulator",
            StartEmulatorAsync: _ => throw new InvalidOperationException("boom emulator")))
            .WaitAsync(TimeSpan.FromSeconds(2));
        Check.Equal(EmulatorStartupOutcome.Failed, emulatorThrew.Outcome, "emulator exception outcome");
        Check.Equal(EmulatorStartupStage.StartEmulator, emulatorThrew.FailedStage, "emulator exception stage");
        Check.Equal("boom emulator", emulatorThrew.Message, "emulator exception message");

        var probeThrew = await queue.EnqueueAsync(new EmulatorStartupRequest(
            "throw-probe",
            StartEmulatorAsync: _ => Task.FromResult(EmulatorStartupStepResult.Success()),
            IsAdbOnlineAsync: _ => throw new InvalidOperationException("boom probe"),
            StartGameAsync: _ => Task.FromResult(EmulatorStartupStepResult.Success())))
            .WaitAsync(TimeSpan.FromSeconds(2));
        Check.Equal(EmulatorStartupOutcome.Failed, probeThrew.Outcome, "probe exception outcome");
        Check.Equal(EmulatorStartupStage.WaitForAdbOnline, probeThrew.FailedStage, "probe exception stage");
        Check.Equal("boom probe", probeThrew.Message, "probe exception message");

        var final = await queue.EnqueueAsync(new EmulatorStartupRequest(
            "after-failures",
            StartEmulatorAsync: _ => Task.FromResult(EmulatorStartupStepResult.Success())))
            .WaitAsync(TimeSpan.FromSeconds(2));
        Check.True(final.Succeeded, "queue still works after failures");
    }

    [TestCase("Q11")]
    public static async Task Q11_CancelDuringGameDelayReleasesQueue()
    {
        var gameDelayStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var queue = new EmulatorStartupQueue(
            new EmulatorStartupOptions
            {
                EmulatorSpacing = TimeSpan.Zero,
                GameStartDelayAfterAdbOnline = TimeSpan.FromSeconds(15),
                AdbOnlineTimeout = TimeSpan.FromSeconds(120),
                AdbPollInterval = TimeSpan.FromSeconds(1)
            },
            async (delay, ct) =>
            {
                if (delay == TimeSpan.FromSeconds(15))
                {
                    gameDelayStarted.TrySetResult(true);
                    await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                }
            });

        var gameCalled = false;
        var first = queue.EnqueueAsync(new EmulatorStartupRequest(
            "dev-a",
            StartEmulatorAsync: _ => Task.FromResult(EmulatorStartupStepResult.Success()),
            IsAdbOnlineAsync: _ => Task.FromResult(true),
            StartGameAsync: _ =>
            {
                gameCalled = true;
                return Task.FromResult(EmulatorStartupStepResult.Success());
            }));
        await gameDelayStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

        var nextRan = false;
        var next = queue.EnqueueAsync(new EmulatorStartupRequest(
            "dev-b",
            StartEmulatorAsync: _ =>
            {
                nextRan = true;
                return Task.FromResult(EmulatorStartupStepResult.Success());
            }));

        Check.True(queue.Cancel("dev-a"), "cancel during game delay succeeds");
        var canceled = await first.WaitAsync(TimeSpan.FromSeconds(2));
        Check.Equal(EmulatorStartupOutcome.Canceled, canceled.Outcome, "job canceled during game delay");
        Check.True(!gameCalled, "game callback not called after cancel");
        var nextResult = await next.WaitAsync(TimeSpan.FromSeconds(2));
        Check.True(nextResult.Succeeded && nextRan, "next job runs after cancel during delay");
    }

    [TestCase("Q12")]
    public static async Task Q12_GameOnlyPipelineWaitsAdbThenGameDelayWithoutEmulatorSpacing()
    {
        var delays = new List<TimeSpan>();
        var events = new List<string>();
        var probes = 0;
        var queue = new EmulatorStartupQueue(
            new EmulatorStartupOptions
            {
                EmulatorSpacing = TimeSpan.FromSeconds(20),
                GameStartDelayAfterAdbOnline = TimeSpan.FromSeconds(15),
                AdbOnlineTimeout = TimeSpan.FromSeconds(120),
                AdbPollInterval = TimeSpan.FromSeconds(1)
            },
            (delay, ct) =>
            {
                ct.ThrowIfCancellationRequested();
                lock (delays) delays.Add(delay);
                return Task.CompletedTask;
            });

        var result = await queue.EnqueueAsync(new EmulatorStartupRequest(
            "game-only",
            IsAdbOnlineAsync: _ =>
            {
                var count = Interlocked.Increment(ref probes);
                lock (events) events.Add($"probe:{count}");
                return Task.FromResult(count >= 2);
            },
            StartGameAsync: _ =>
            {
                lock (events) events.Add("start-game");
                return Task.FromResult(EmulatorStartupStepResult.Success());
            })).WaitAsync(TimeSpan.FromSeconds(2));

        Check.True(result.Succeeded, "game-only pipeline completed");
        lock (events) Check.Sequence(new[] { "probe:1", "probe:2", "start-game" }, events, "game-only pipeline order");
        Check.Sequence(
            new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(15) },
            delays,
            "game-only pipeline skips emulator spacing");
    }

    [TestCase("Q13")]
    public static async Task Q13_LogsLifecycleWaitDurationsAndQueueState()
    {
        var logs = new List<EmulatorStartupLogEntry>();
        var options = new EmulatorStartupOptions
        {
            EmulatorSpacing = TimeSpan.FromSeconds(20),
            GameStartDelayAfterAdbOnline = TimeSpan.FromSeconds(15),
            AdbOnlineTimeout = TimeSpan.FromSeconds(120),
            AdbPollInterval = TimeSpan.FromSeconds(1)
        };
        var queue = new EmulatorStartupQueue(
            options,
            (delay, ct) =>
            {
                ct.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            },
            log: entry => { lock (logs) logs.Add(entry); });

        var releaseFirst = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = queue.EnqueueAsync(new EmulatorStartupRequest(
            "dev-a",
            StartEmulatorAsync: async _ =>
            {
                firstStarted.TrySetResult(true);
                await releaseFirst.Task;
                return EmulatorStartupStepResult.Success();
            }));
        await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

        var second = queue.EnqueueAsync(new EmulatorStartupRequest(
            "dev-b",
            StartEmulatorAsync: _ => Task.FromResult(EmulatorStartupStepResult.Success()),
            IsAdbOnlineAsync: _ => Task.FromResult(true),
            StartGameAsync: _ => Task.FromResult(EmulatorStartupStepResult.Success())));
        var duplicate = queue.EnqueueAsync(new EmulatorStartupRequest(
            " DEV-B ",
            StartEmulatorAsync: _ => Task.FromResult(EmulatorStartupStepResult.Success())));

        releaseFirst.SetResult(true);
        var results = await Task.WhenAll(first, second, duplicate).WaitAsync(TimeSpan.FromSeconds(2));
        Check.True(results.All(result => result.Succeeded), "all logged jobs succeed");

        EmulatorStartupLogEntry[] snapshot;
        lock (logs) snapshot = logs.ToArray();

        Check.True(
            snapshot.Any(e => e.DeviceKey == "dev-a" && e.Kind == EmulatorStartupEventKind.Queued && e.QueuePosition == 1),
            "first job logs queue position 1");
        Check.True(
            snapshot.Any(e => e.DeviceKey == "dev-b" && e.Kind == EmulatorStartupEventKind.Queued && e.QueuePosition == 2),
            "second job logs queue position 2");
        Check.True(
            snapshot.Any(e => e.DeviceKey == "dev-b" && e.Kind == EmulatorStartupEventKind.Deduplicated),
            "duplicate key logs dedupe event");
        Check.True(
            snapshot.Any(e => e.DeviceKey == "dev-a" && e.Kind == EmulatorStartupEventKind.StageStarted && e.Stage == EmulatorStartupStage.StartEmulator),
            "emulator start step logged");

        var spacingWait = snapshot.FirstOrDefault(e =>
            e.DeviceKey == "dev-b" && e.Kind == EmulatorStartupEventKind.Waiting && e.Stage == EmulatorStartupStage.StartEmulator);
        Check.NotNull(spacingWait, "second job logs emulator spacing wait");
        Check.True(
            spacingWait!.WaitDuration > TimeSpan.FromSeconds(19) && spacingWait.WaitDuration <= TimeSpan.FromSeconds(20),
            "spacing wait logs remaining duration");
        Check.True(spacingWait.Message.Contains("giây", StringComparison.Ordinal), "spacing wait message includes duration");

        var adbWait = snapshot.First(e =>
            e.DeviceKey == "dev-b" && e.Kind == EmulatorStartupEventKind.Waiting && e.Stage == EmulatorStartupStage.WaitForAdbOnline);
        Check.Equal(TimeSpan.FromSeconds(120), adbWait.WaitDuration, "ADB wait limit logged");
        var gameWait = snapshot.First(e =>
            e.DeviceKey == "dev-b" && e.Kind == EmulatorStartupEventKind.Waiting && e.Stage == EmulatorStartupStage.StartGame);
        Check.Equal(TimeSpan.FromSeconds(15), gameWait.WaitDuration, "15 second game warm-up logged");

        var completedB = snapshot.First(e => e.DeviceKey == "dev-b" && e.Kind == EmulatorStartupEventKind.Completed);
        Check.NotNull(completedB.WaitDuration, "completion logs elapsed duration");
        Check.True(
            completedB.Message.Contains("tiến trình kế tiếp", StringComparison.Ordinal),
            "completion log tells the next pipeline can continue");

        var idle = snapshot.Last(e => e.Kind == EmulatorStartupEventKind.QueueIdle);
        Check.True(idle.Message.Contains("trống", StringComparison.Ordinal), "queue idle event emitted when queue empties");
    }

    [TestCase("Q14")]
    public static async Task Q14_HungCallbacksTimeOutLogAndReleaseQueue()
    {
        var logs = new List<EmulatorStartupLogEntry>();
        var options = new EmulatorStartupOptions
        {
            EmulatorSpacing = TimeSpan.Zero,
            GameStartDelayAfterAdbOnline = TimeSpan.Zero,
            AdbOnlineTimeout = TimeSpan.FromSeconds(120),
            AdbPollInterval = TimeSpan.FromSeconds(1),
            StartEmulatorTimeout = TimeSpan.FromMilliseconds(80),
            StartGameTimeout = TimeSpan.FromMilliseconds(80)
        };
        var queue = new EmulatorStartupQueue(
            options,
            (_, _) => Task.CompletedTask,
            log: entry => { lock (logs) logs.Add(entry); });

        var emulatorCallbackCanceled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var hungEmulator = queue.EnqueueAsync(new EmulatorStartupRequest(
            "dev-hang-emulator",
            StartEmulatorAsync: async ct =>
            {
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                }
                catch (OperationCanceledException)
                {
                    emulatorCallbackCanceled.TrySetResult(true);
                    throw;
                }
                return EmulatorStartupStepResult.Success();
            }));
        var nextAfterEmulator = queue.EnqueueAsync(new EmulatorStartupRequest(
            "dev-next-1",
            StartEmulatorAsync: _ => Task.FromResult(EmulatorStartupStepResult.Success())));

        var hungEmulatorResult = await hungEmulator.WaitAsync(TimeSpan.FromSeconds(2));
        Check.Equal(EmulatorStartupOutcome.TimedOut, hungEmulatorResult.Outcome, "hung emulator callback times out");
        Check.Equal(EmulatorStartupStage.StartEmulator, hungEmulatorResult.FailedStage, "emulator timeout stage recorded");
        Check.True(hungEmulatorResult.Message.Contains("giây", StringComparison.Ordinal), "timeout message includes limit");
        Check.True(
            await emulatorCallbackCanceled.Task.WaitAsync(TimeSpan.FromSeconds(2)),
            "timed out callback receives cancellation");
        Check.True((await nextAfterEmulator.WaitAsync(TimeSpan.FromSeconds(2))).Succeeded, "queue continues after callback timeout");

        var gameCallbackCanceled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var hungGame = queue.EnqueueAsync(new EmulatorStartupRequest(
            "dev-hang-game",
            StartEmulatorAsync: _ => Task.FromResult(EmulatorStartupStepResult.Success()),
            IsAdbOnlineAsync: _ => Task.FromResult(true),
            StartGameAsync: async ct =>
            {
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                }
                catch (OperationCanceledException)
                {
                    gameCallbackCanceled.TrySetResult(true);
                    throw;
                }
                return EmulatorStartupStepResult.Success();
            }));
        var nextAfterGame = queue.EnqueueAsync(new EmulatorStartupRequest(
            "dev-next-2",
            StartEmulatorAsync: _ => Task.FromResult(EmulatorStartupStepResult.Success())));

        var hungGameResult = await hungGame.WaitAsync(TimeSpan.FromSeconds(2));
        Check.Equal(EmulatorStartupOutcome.TimedOut, hungGameResult.Outcome, "hung game callback times out");
        Check.Equal(EmulatorStartupStage.StartGame, hungGameResult.FailedStage, "game timeout stage recorded");
        Check.True(
            await gameCallbackCanceled.Task.WaitAsync(TimeSpan.FromSeconds(2)),
            "timed out game callback receives cancellation");
        var finalResult = await nextAfterGame.WaitAsync(TimeSpan.FromSeconds(2));
        Check.True(finalResult.Succeeded, "queue continues after game callback timeout");

        EmulatorStartupLogEntry[] snapshot;
        lock (logs) snapshot = logs.ToArray();
        Check.True(
            snapshot.Any(e => e.DeviceKey == "dev-hang-emulator" && e.Kind == EmulatorStartupEventKind.TimedOut && e.Stage == EmulatorStartupStage.StartEmulator),
            "emulator timeout logged");
        Check.True(
            snapshot.Any(e => e.DeviceKey == "dev-hang-game" && e.Kind == EmulatorStartupEventKind.TimedOut && e.Stage == EmulatorStartupStage.StartGame),
            "game timeout logged");
        Check.True(
            snapshot.Any(e => e.DeviceKey == "dev-next-2" && e.Kind == EmulatorStartupEventKind.Completed),
            "final job completion logged");
        Check.True(snapshot.Any(e => e.Kind == EmulatorStartupEventKind.QueueIdle), "queue idle logged after timeouts");
    }
}
