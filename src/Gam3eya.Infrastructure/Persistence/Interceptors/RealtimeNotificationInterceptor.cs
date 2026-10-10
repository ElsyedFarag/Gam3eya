using System.Runtime.CompilerServices;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Gam3eya.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Turns "a Notification row was just committed" into a real-time push,
/// without touching any of the ~50 handlers that create notifications
/// through <c>NotificationDispatcher</c>.
///
/// Two phases, because the push must only happen if the transaction really
/// committed - telling a user about something that was then rolled back
/// would be worse than no push at all:
///  1. SavingChanges: remember which Notification rows are being inserted;
///  2. SavedChanges: now that they are durable, publish them.
///
/// A failed push is logged and swallowed - the data is already safely saved
/// and the client polls as a fallback.
/// </summary>
public sealed class RealtimeNotificationInterceptor : SaveChangesInterceptor
{
    // One entry per in-flight DbContext. (Interceptor instances are shared;
    // the pending list must belong to the context doing the saving.)
    private readonly ConditionalWeakTable<DbContext, List<RealtimeNotification>> _pending = new();

    private readonly IServiceProvider _services;
    private readonly ILogger<RealtimeNotificationInterceptor> _logger;

    public RealtimeNotificationInterceptor(
        IServiceProvider services,
        ILogger<RealtimeNotificationInterceptor> logger)
    {
        _services = services;
        _logger = logger;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Capture(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        Capture(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        await PublishPendingAsync(eventData.Context, cancellationToken);
        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        // Sync saves are not used by the app; drop the pending list rather
        // than blocking a thread on a network push.
        if (eventData.Context is { } context)
        {
            _pending.Remove(context);
        }

        return base.SavedChanges(eventData, result);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        if (eventData.Context is { } context)
        {
            _pending.Remove(context);
        }

        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(
        DbContextErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } context)
        {
            _pending.Remove(context);
        }

        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    private void Capture(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var added = context.ChangeTracker
            .Entries<Notification>()
            .Where(e => e.State == EntityState.Added)
            .Select(e => new RealtimeNotification(
                e.Entity.Id,
                e.Entity.UserId,
                e.Entity.Title,
                e.Entity.Message,
                e.Entity.Type.ToString(),
                e.Entity.CreatedAt))
            .ToList();

        // Replace, never append: SqlServer's retry-on-failure strategy runs
        // SaveChanges more than once, and each attempt must start clean.
        _pending.Remove(context);
        if (added.Count > 0)
        {
            _pending.Add(context, added);
        }
    }

    private async Task PublishPendingAsync(DbContext? context, CancellationToken cancellationToken)
    {
        if (context is null || !_pending.TryGetValue(context, out var notifications))
        {
            return;
        }

        _pending.Remove(context);

        try
        {
            // Optional: absent in hosts that don't run SignalR (design-time
            // tooling, a future worker process) - then this is a no-op.
            var publisher = _services.GetService<IRealtimeNotificationPublisher>();
            if (publisher is not null)
            {
                await publisher.PublishAsync(notifications, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[Realtime] Failed to push {Count} notification(s); clients will pick them up by polling.", notifications.Count);
        }
    }
}
