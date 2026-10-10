using FluentAssertions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using Gam3eya.Infrastructure.Persistence;
using Gam3eya.Infrastructure.Persistence.Interceptors;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// The interceptor is what turns "a Notification row was committed" into a
/// live push. These tests pin down the rules that matter: push only AFTER a
/// successful save, push only what was inserted, and never let a broken push
/// break the save. (They use a fake publisher - no sockets - so they run in
/// milliseconds.)
/// </summary>
public class RealtimeNotificationInterceptorTests
{
    private sealed class FakePublisher : IRealtimeNotificationPublisher
    {
        public List<RealtimeNotification> Published { get; } = new();
        public bool Throw { get; set; }

        public Task PublishAsync(IReadOnlyList<RealtimeNotification> notifications, CancellationToken cancellationToken)
        {
            if (Throw)
            {
                throw new InvalidOperationException("hub is down");
            }

            Published.AddRange(notifications);
            return Task.CompletedTask;
        }
    }

    private static (Gam3eyaDbContext Db, FakePublisher Publisher) Create(bool registerPublisher = true)
    {
        var publisher = new FakePublisher();

        var services = new ServiceCollection();
        if (registerPublisher)
        {
            services.AddSingleton<IRealtimeNotificationPublisher>(publisher);
        }

        var interceptor = new RealtimeNotificationInterceptor(
            services.BuildServiceProvider(),
            NullLogger<RealtimeNotificationInterceptor>.Instance);

        var options = new DbContextOptionsBuilder<Gam3eyaDbContext>()
            .UseInMemoryDatabase($"interceptor-{Guid.NewGuid()}")
            .AddInterceptors(interceptor)
            .Options;

        return (new Gam3eyaDbContext(options, new HttpContextAccessor()), publisher);
    }

    private static Notification NewNotification(Guid userId, string title = "عنوان") => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        Title = title,
        Message = "رسالة",
        Type = NotificationType.Payment,
    };

    [Fact]
    public async Task A_committed_notification_is_pushed_to_its_recipient()
    {
        var (db, publisher) = Create();
        var userId = Guid.NewGuid();
        var notification = NewNotification(userId, "تم استلام دفعتك");

        db.Notifications.Add(notification);
        await db.SaveChangesAsync();

        var pushed = publisher.Published.Should().ContainSingle().Subject;
        pushed.Id.Should().Be(notification.Id);
        pushed.UserId.Should().Be(userId);
        pushed.Title.Should().Be("تم استلام دفعتك");
        pushed.Type.Should().Be("Payment");
        pushed.CreatedAt.Should().NotBe(default, "the push must carry the stamped creation time, not the unset default");
    }

    [Fact]
    public async Task Several_notifications_in_one_save_are_all_pushed_once()
    {
        var (db, publisher) = Create();
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        db.Notifications.AddRange(NewNotification(a), NewNotification(b), NewNotification(a));
        await db.SaveChangesAsync();

        publisher.Published.Should().HaveCount(3);
        publisher.Published.Count(n => n.UserId == a).Should().Be(2);
        publisher.Published.Count(n => n.UserId == b).Should().Be(1);
    }

    [Fact]
    public async Task Saving_without_new_notifications_pushes_nothing()
    {
        var (db, publisher) = Create();
        db.Notifications.Add(NewNotification(Guid.NewGuid()));
        await db.SaveChangesAsync();
        publisher.Published.Clear();

        // Editing an existing row (mark as read) is not a new notification.
        var existing = await db.Notifications.FirstAsync();
        existing.IsRead = true;
        await db.SaveChangesAsync();

        publisher.Published.Should().BeEmpty();
    }

    [Fact]
    public async Task A_save_that_fails_pushes_nothing()
    {
        var (db, publisher) = Create();
        var duplicate = NewNotification(Guid.NewGuid());
        db.Notifications.Add(duplicate);
        await db.SaveChangesAsync();
        publisher.Published.Clear();

        // Same primary key again -> the save throws and nothing is committed.
        db.ChangeTracker.Clear();
        db.Notifications.Add(new Notification
        {
            Id = duplicate.Id,
            UserId = duplicate.UserId,
            Title = "x",
            Message = "y",
        });

        var save = () => db.SaveChangesAsync();

        await save.Should().ThrowAsync<Exception>();
        publisher.Published.Should().BeEmpty("never announce something that was not saved");
    }

    [Fact]
    public async Task A_failing_publisher_never_fails_the_save()
    {
        var (db, publisher) = Create();
        publisher.Throw = true;
        var notification = NewNotification(Guid.NewGuid());

        db.Notifications.Add(notification);
        var save = () => db.SaveChangesAsync();

        await save.Should().NotThrowAsync();
        (await db.Notifications.CountAsync(n => n.Id == notification.Id)).Should().Be(1, "the data is saved regardless");
    }

    [Fact]
    public async Task Hosts_without_a_publisher_just_save()
    {
        var (db, _) = Create(registerPublisher: false);

        db.Notifications.Add(NewNotification(Guid.NewGuid()));
        var save = () => db.SaveChangesAsync();

        await save.Should().NotThrowAsync();
    }

    [Fact]
    public async Task A_stale_pending_list_from_a_failed_save_does_not_leak_into_the_next_one()
    {
        var (db, publisher) = Create();
        var first = NewNotification(Guid.NewGuid());
        db.Notifications.Add(first);
        await db.SaveChangesAsync();
        publisher.Published.Clear();

        db.ChangeTracker.Clear();
        db.Notifications.Add(new Notification { Id = first.Id, UserId = first.UserId, Title = "dup", Message = "dup" });
        await ((Func<Task>)(() => db.SaveChangesAsync())).Should().ThrowAsync<Exception>();

        db.ChangeTracker.Clear();
        var next = NewNotification(Guid.NewGuid(), "التالي");
        db.Notifications.Add(next);
        await db.SaveChangesAsync();

        publisher.Published.Should().ContainSingle().Which.Id.Should().Be(next.Id);
    }
}
