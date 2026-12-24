using GymHub.Application.DTOs.Reports;
using GymHub.Application.Interfaces;

namespace GymHub.Application.Services;

public interface IAdminReportService
{
    Task<AttendanceReportSummaryDto> GetAttendanceReportAsync(
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        CancellationToken ct = default);
}

public sealed class AdminReportService(IAdminReportRepository reportRepository) : IAdminReportService
{
    public async Task<AttendanceReportSummaryDto> GetAttendanceReportAsync(
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        CancellationToken ct = default)
    {
        var items = await reportRepository.GetAttendanceReportAsync(from, to, ct);

        var totalSessions = items.Sum(x => x.TotalSessions);
        var totalCapacity = items.Sum(x => x.TotalCapacity);
        var totalBooked = items.Sum(x => x.Booked);
        var totalWaitlisted = items.Sum(x => x.Waitlisted);
        var totalCheckedIn = items.Sum(x => x.CheckedIn);
        var totalNoShow = items.Sum(x => x.NoShow);

        var overallFillRate = totalCapacity > 0
            ? Math.Round((double)(totalBooked + totalCheckedIn) / totalCapacity * 100.0, 1)
            : 0.0;

        return new AttendanceReportSummaryDto(
            totalSessions,
            totalCapacity,
            totalBooked,
            totalWaitlisted,
            totalCheckedIn,
            totalNoShow,
            overallFillRate,
            items);
    }
}
