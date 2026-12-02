using DocumentManagement.Application.Features.Documents.PurgeArchivedDocuments;
using DocumentManagement.Infrastructure.Options;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DocumentManagement.Infrastructure.BackgroundServices;

internal sealed class ArchivedDocumentCleanupService(
    IServiceScopeFactory scopeFactory,
    IOptions<ArchivedDocumentCleanupOptions> options,
    TimeProvider clock,
    ILogger<ArchivedDocumentCleanupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            logger.LogInformation("Archived document cleanup is disabled.");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(settings.CheckIntervalSeconds), clock);
        try
        {
            do
            {
                stoppingToken.ThrowIfCancellationRequested();
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var sender = scope.ServiceProvider.GetRequiredService<ISender>();
                    var cutoff = clock.GetUtcNow().AddSeconds(-settings.RetentionSeconds);
                    var result = await sender.Send(
                        new PurgeArchivedDocumentsCommand(cutoff, settings.BatchSize), stoppingToken);

                    if (!result.IsSuccess)
                        logger.LogWarning("Archived document cleanup returned {ErrorCode}.", result.Error?.Code);
                    else if (result.Value is { } counts && (counts.Purged > 0 || counts.Failed > 0))
                        logger.LogInformation(
                            "Archived document cleanup purged {Purged} documents and failed to purge {Failed}.",
                            counts.Purged, counts.Failed);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Archived document cleanup failed. The next cycle will retry.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
