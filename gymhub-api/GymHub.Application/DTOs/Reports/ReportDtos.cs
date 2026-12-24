namespace GymHub.Application.DTOs.Reports;

public sealed record ClassAttendanceReportItemDto(
    Guid ClassTypeId,
    string ClassType,
    string ClassTypeSlug,
    int TotalSessions,
    int TotalCapacity,
    int Booked,
    int Waitlisted,
    int CheckedIn,
    int NoShow,
    int Cancelled,
    double FillRate);

public sealed record AttendanceReportSummaryDto(
    int TotalSessions,
    int TotalCapacity,
    int TotalBooked,
    int TotalWaitlisted,
    int TotalCheckedIn,
    int TotalNoShow,
    double OverallFillRate,
    IReadOnlyList<ClassAttendanceReportItemDto> Items);
