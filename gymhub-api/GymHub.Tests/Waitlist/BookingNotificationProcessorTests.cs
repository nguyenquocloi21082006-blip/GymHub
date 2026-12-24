using GymHub.Application.DTOs.Waitlist;
using GymHub.Application.Interfaces;
using GymHub.Infrastructure.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace GymHub.Tests.Waitlist;

public sealed class BookingNotificationProcessorTests
{
    [Fact]
    public async Task ProcessAsync_DuplicateEventId_SendsEmailOnlyOnce()
    {
        var emailSender = new Mock<IEmailSender>();
        emailSender
            .Setup(s => s.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmailSendResult(true, "TestTransport"));

        var logStore = new NotificationLogStore();
        var processor = new BookingNotificationProcessor(
            emailSender.Object,
            logStore,
            TimeProvider.System,
            NullLogger<BookingNotificationProcessor>.Instance);

        var evt = new BookingNotificationEvent(
            EventId: Guid.NewGuid(),
            EventType: "WaitlistPromoted",
            BookingId: Guid.NewGuid(),
            SessionId: Guid.NewGuid(),
            MemberId: Guid.NewGuid(),
            MemberName: "Nguyễn Văn An",
            MemberEmail: "an.nguyen@gymhub.vn",
            ClassTypeName: "Yoga cơ bản",
            Room: "Studio A",
            StartsAt: DateTimeOffset.UtcNow.AddHours(2),
            EndsAt: DateTimeOffset.UtcNow.AddHours(3),
            OccurredAt: DateTimeOffset.UtcNow);

        var firstResult = await processor.ProcessAsync(evt);
        var secondResult = await processor.ProcessAsync(evt);

        Assert.True(firstResult);
        Assert.False(secondResult);
        emailSender.Verify(s => s.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Single(logStore.GetRecent());
    }
}
