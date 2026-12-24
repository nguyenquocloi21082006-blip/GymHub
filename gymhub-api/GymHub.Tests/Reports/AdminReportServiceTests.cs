using GymHub.Application.DTOs.Reports;
using GymHub.Application.Interfaces;
using GymHub.Application.Services;
using Moq;

namespace GymHub.Tests.Reports;

public sealed class AdminReportServiceTests
{
    [Fact]
    public async Task GetAttendanceReportAsync_AggregatesTotalsAndOverallFillRate()
    {
        var repo = new Mock<IAdminReportRepository>();
        repo.Setup(r => r.GetAttendanceReportAsync(null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new ClassAttendanceReportItemDto(Guid.NewGuid(), "Yoga cơ bản", "yoga-co-ban", 4, 40, 12, 3, 20, 2, 1, 80.0),
                new ClassAttendanceReportItemDto(Guid.NewGuid(), "HIIT đốt mỡ", "hiit-dot-mo", 2, 20, 4, 1, 12, 1, 0, 80.0)
            ]);

        var service = new AdminReportService(repo.Object);
        var summary = await service.GetAttendanceReportAsync();

        Assert.Equal(6, summary.TotalSessions);
        Assert.Equal(60, summary.TotalCapacity);
        Assert.Equal(16, summary.TotalBooked);
        Assert.Equal(4, summary.TotalWaitlisted);
        Assert.Equal(32, summary.TotalCheckedIn);
        Assert.Equal(3, summary.TotalNoShow);
        Assert.Equal(80.0, summary.OverallFillRate);
        Assert.Equal(2, summary.Items.Count);
    }
}
