using GymHub.Application.DTOs.Reports;
using GymHub.Application.DTOs.Waitlist;
using GymHub.Domain.Entities;

namespace GymHub.Application.Interfaces;

public interface IWaitlistRepository
{
    Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken ct = default);

    Task<ClassSession?> GetSessionForUpdateAsync(Guid sessionId, CancellationToken ct = default);
    Task<int> CountActiveBookingsAsync(Guid sessionId, CancellationToken ct = default);
    Task<Booking?> GetBookingBySessionAndMemberAsync(Guid sessionId, Guid memberId, CancellationToken ct = default);
    Task<IReadOnlyList<Booking>> GetWaitlistQueueAsync(Guid sessionId, CancellationToken ct = default);
    Task<IReadOnlyList<Booking>> GetWaitlistedBookingsByMemberAsync(Guid memberId, CancellationToken ct = default);
    Task<bool> HasActiveMembershipOnAsync(Guid memberId, DateOnly sessionDate, CancellationToken ct = default);
    Task<bool> HasOverlappingActiveBookingAsync(
        Guid memberId,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        Guid excludeSessionId,
        CancellationToken ct = default);
    Task<IReadOnlyDictionary<Guid, Member>> GetMembersByIdsAsync(
        IEnumerable<Guid> memberIds,
        CancellationToken ct = default);
    Task AddBookingAsync(Booking booking, CancellationToken ct = default);
}

public interface IAdminReportRepository
{
    Task<IReadOnlyList<ClassAttendanceReportItemDto>> GetAttendanceReportAsync(
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        CancellationToken ct = default);
}

public interface IBookingEventPublisher
{
    Task PublishAsync(BookingNotificationEvent notificationEvent, CancellationToken ct = default);
}

public sealed record EmailMessage(
    string ToEmail,
    string ToName,
    string Subject,
    string BodyText);

public sealed record EmailSendResult(
    bool Sent,
    string Transport);

public interface IEmailSender
{
    Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken ct = default);
}

public interface INotificationLogStore
{
    bool TryMarkProcessed(Guid eventId);
    void AddLog(NotificationLogDto log);
    IReadOnlyList<NotificationLogDto> GetRecent(int limit = 50);
}
