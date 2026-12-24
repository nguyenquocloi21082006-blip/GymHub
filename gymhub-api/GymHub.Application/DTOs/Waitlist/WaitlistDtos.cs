namespace GymHub.Application.DTOs.Waitlist;

public sealed record WaitlistEntryDto(
    Guid BookingId,
    Guid SessionId,
    Guid MemberId,
    string MemberName,
    string MemberEmail,
    int Position,
    DateTimeOffset JoinedAt,
    string Status);

public sealed record SessionWaitlistResponseDto(
    Guid SessionId,
    string ClassTypeName,
    int Capacity,
    int BookedCount,
    int WaitlistCount,
    int? MyPosition,
    Guid? MyBookingId,
    IReadOnlyList<WaitlistEntryDto> Entries);

public sealed record MyWaitlistItemDto(
    Guid BookingId,
    Guid SessionId,
    string ClassTypeName,
    string ClassTypeSlug,
    string TrainerName,
    string Room,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    int Position,
    int TotalWaiting,
    DateTimeOffset JoinedAt);

public sealed record WaitlistActionResultDto(
    Guid BookingId,
    Guid SessionId,
    string Status,
    int? Position,
    string Message);

public sealed record WaitlistPromotionResultDto(
    bool Promoted,
    Guid? BookingId,
    Guid? MemberId,
    string? MemberName,
    string? MemberEmail,
    Guid? EventId,
    string Message,
    IReadOnlyList<string> SkippedReasons);

public sealed record BookingNotificationEvent(
    Guid EventId,
    string EventType,
    Guid BookingId,
    Guid SessionId,
    Guid MemberId,
    string MemberName,
    string MemberEmail,
    string ClassTypeName,
    string Room,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    DateTimeOffset OccurredAt);

public sealed record NotificationLogDto(
    Guid EventId,
    string EventType,
    string RecipientEmail,
    string RecipientName,
    string Subject,
    string BodyPreview,
    string Transport,
    bool Sent,
    DateTimeOffset ProcessedAt);
