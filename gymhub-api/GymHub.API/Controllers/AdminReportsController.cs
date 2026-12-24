using GymHub.Application.DTOs.Reports;
using GymHub.Application.DTOs.Waitlist;
using GymHub.Application.Interfaces;
using GymHub.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymHub.API.Controllers;

[ApiController]
[Authorize(Policy = "AdminPolicy")]
[Route("api/admin/reports")]
public sealed class AdminReportsController(IAdminReportService reportService) : ControllerBase
{
    [HttpGet("attendance")]
    public async Task<ActionResult<AttendanceReportSummaryDto>> GetAttendanceReport(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        CancellationToken ct)
    {
        return Ok(await reportService.GetAttendanceReportAsync(from, to, ct));
    }
}

[ApiController]
[Authorize(Policy = "AdminPolicy")]
[Route("api/admin/notifications")]
public sealed class AdminNotificationsController(
    INotificationLogStore logStore,
    IBookingEventPublisher eventPublisher,
    TimeProvider clock) : ControllerBase
{
    [HttpGet]
    public ActionResult<IReadOnlyList<NotificationLogDto>> GetRecent([FromQuery] int limit = 50) =>
        Ok(logStore.GetRecent(limit));

    /// <summary>
    /// Cho phép Admin bắn 1 sự kiện mẫu lên Kafka/Worker để demo độc lập luồng gửi email (Mốc 3 · Người B).
    /// </summary>
    [HttpPost("test-event")]
    public async Task<ActionResult<object>> SendTestEvent(
        [FromBody] TestNotificationRequest request,
        CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var eventId = Guid.NewGuid();
        var evt = new BookingNotificationEvent(
            EventId: eventId,
            EventType: "WaitlistPromoted",
            BookingId: Guid.NewGuid(),
            SessionId: Guid.NewGuid(),
            MemberId: Guid.NewGuid(),
            MemberName: string.IsNullOrWhiteSpace(request.MemberName) ? "Nguyễn Văn An" : request.MemberName.Trim(),
            MemberEmail: string.IsNullOrWhiteSpace(request.MemberEmail) ? "an.nguyen@gymhub.vn" : request.MemberEmail.Trim(),
            ClassTypeName: string.IsNullOrWhiteSpace(request.ClassTypeName) ? "Yoga cơ bản" : request.ClassTypeName.Trim(),
            Room: string.IsNullOrWhiteSpace(request.Room) ? "Studio A" : request.Room.Trim(),
            StartsAt: now.AddHours(3),
            EndsAt: now.AddHours(4),
            OccurredAt: now);

        await eventPublisher.PublishAsync(evt, ct);

        return StatusCode(StatusCodes.Status202Accepted, new
        {
            eventId,
            message = "Đã đẩy sự kiện mẫu vào hàng đợi Kafka/Worker."
        });
    }
}

public sealed record TestNotificationRequest(
    string? MemberName,
    string? MemberEmail,
    string? ClassTypeName,
    string? Room);
