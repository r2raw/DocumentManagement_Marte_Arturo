using System.Threading.Channels;
using DocumentManagement.Application;
using DocumentManagement.Application.Features.Documents.PurgeArchivedDocuments;
using DocumentManagement.Domain.Common;
using DocumentManagement.Infrastructure.Options;
using DocumentManagement.Infrastructure.Storage;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DocumentManagement.Infrastructure.Tests;

public sealed class CleanupWorkerTests
{
    [Theory]
    [InlineData("RetentionSeconds", "0")]
    [InlineData("RetentionSeconds", "-1")]
    [InlineData("CheckIntervalSeconds", "0")]
    [InlineData("CheckIntervalSeconds", "-1")]
    [InlineData("CheckIntervalSeconds", "4294968")]
    [InlineData("BatchSize", "0")]
    [InlineData("BatchSize", "-1")]
    [InlineData("BatchSize", null)]
    public void Startup_rejects_invalid_or_missing_cleanup_configuration(string field, string? value)
    {
        var settings = Settings();
        if (value is null) settings.Remove($"ArchivedDocumentCleanup:{field}");
        else settings[$"ArchivedDocumentCleanup:{field}"] = value;
        using var provider = Register(settings).BuildServiceProvider();
        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());
    }

    [Fact]
    public async Task Worker_runs_immediately_recovers_after_failure_and_disposes_each_scope()
    {
        var clock = new ManualClock(DateTimeOffset.Parse("2026-12-01T10:00:00Z"));
        var cycles = Channel.CreateUnbounded<Cycle>();
        var services = Register(Settings()).AddApplication();
        services.AddSingleton<TimeProvider>(clock);
        services.AddScoped<IRequestHandler<PurgeArchivedDocumentsCommand, Result<PurgeArchivedDocumentsResult>>>(
            _ => new ObservedHandler(cycles.Writer));
        await using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IStartupValidator>().Validate();
        var worker = Assert.IsAssignableFrom<BackgroundService>(provider.GetRequiredService<IHostedService>());
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await worker.StartAsync(timeout.Token);

        var first = await cycles.Reader.ReadAsync(timeout.Token);
        Assert.Equal(10, clock.Period.TotalSeconds);
        Assert.Equal(new PurgeArchivedDocumentsCommand(clock.Now.AddSeconds(-60), 3), first.Command);
        clock.Now = clock.Now.AddSeconds(10);
        clock.Tick();
        clock.Tick();
        Assert.False(cycles.Reader.TryRead(out _));
        first.Release.SetException(new IOException("Transient cleanup failure"));

        var second = await cycles.Reader.ReadAsync(timeout.Token);
        Assert.True(first.Disposed.Task.IsCompletedSuccessfully);
        Assert.Equal(clock.Now.AddSeconds(-60), second.Command.CutoffUtc);
        second.Release.SetResult(new PurgeArchivedDocumentsResult(1, 0));
        await second.Disposed.Task.WaitAsync(timeout.Token);
        Assert.False(cycles.Reader.TryRead(out _));

        clock.Tick();
        var third = await cycles.Reader.ReadAsync(timeout.Token);
        await worker.StopAsync(timeout.Token);
        Assert.True(third.Disposed.Task.IsCompletedSuccessfully);
        Assert.True(worker.ExecuteTask!.IsCompletedSuccessfully);
    }

    private static ServiceCollection Register(Dictionary<string, string?> settings)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        return services;
    }

    private static Dictionary<string, string?> Settings() => new()
    {
        ["ConnectionStrings:Default"] = "Server=unused;Database=unused",
        [$"{LocalStorageOptions.SectionName}:RootPath"] = Path.GetTempPath(),
        ["ArchivedDocumentCleanup:Enabled"] = "true",
        ["ArchivedDocumentCleanup:RetentionSeconds"] = "60",
        ["ArchivedDocumentCleanup:CheckIntervalSeconds"] = "10",
        ["ArchivedDocumentCleanup:BatchSize"] = "3"
    };

    private sealed record Cycle(PurgeArchivedDocumentsCommand Command)
    {
        public TaskCompletionSource<PurgeArchivedDocumentsResult> Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Disposed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class ObservedHandler(ChannelWriter<Cycle> cycles)
        : IRequestHandler<PurgeArchivedDocumentsCommand, Result<PurgeArchivedDocumentsResult>>, IDisposable
    {
        private Cycle? current;

        public async Task<Result<PurgeArchivedDocumentsResult>> Handle(PurgeArchivedDocumentsCommand request, CancellationToken ct)
        {
            current = new Cycle(request);
            await cycles.WriteAsync(current, ct);
            return await current.Release.Task.WaitAsync(ct);
        }

        public void Dispose() => current?.Disposed.TrySetResult();
    }

    private sealed class ManualClock(DateTimeOffset now) : TimeProvider
    {
        private Action? tick;
        public DateTimeOffset Now { get; set; } = now;
        public TimeSpan Period { get; private set; }
        public override DateTimeOffset GetUtcNow() => Now;
        public void Tick() => tick!();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Period = period;
            tick = () => callback(state);
            return new ManualTimer();
        }

        private sealed class ManualTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;
            public void Dispose() { }
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
