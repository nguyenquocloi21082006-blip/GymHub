using GymHub.Application.DTOs.Reports;
using GymHub.Application.Interfaces;
using GymHub.Domain.Entities;
using GymHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GymHub.Infrastructure.Persistence.Repositories;

public sealed class WaitlistRepository(GymHubDbContext db) : IWaitlistRepository
{
    public async Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            return await action(ct);
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var result = await action(ct);
            await tx.CommitAsync(ct);
            return result;
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public Task<ClassSession?> GetSessionForUpdateAsync(Guid sessionId, CancellationToken ct = default)
    {
        // Khi đang nằm trong transaction PostgreSQL, khoá dòng class_sessions bằng FOR UPDATE
        // để tránh 2 yêu cầu đặt/đôn chỗ chạy song song làm vượt sức chứa (QT2).
        if (db.Database.IsNpgsql() && db.Database.CurrentTransaction is not null)
        {
            return db.ClassSessions
                .FromSqlInterpolated($"SELECT * FROM class_sessions WHERE id = {sessionId} FOR UPDATE")
                .FirstOrDefaultAsync(ct);
        }

        return db.ClassSessions.FirstOrDefaultAsync(x => x.Id == sessionId, ct);
    }

    public Task<int> CountActiveBookingsAsync(Guid sessionId, CancellationToken ct = default) =>
        db.Bookings.CountAsync(
            b => b.SessionId == sessionId
                && (b.Status == BookingStatus.Booked || b.Status == BookingStatus.CheckedIn),
            ct);

    public Task<Booking?> GetBookingBySessionAndMemberAsync(
        Guid sessionId,
        Guid memberId,
        CancellationToken ct = default) =>
        db.Bookings.FirstOrDefaultAsync(
            b => b.SessionId == sessionId && b.MemberId == memberId,
            ct);

    public async Task<IReadOnlyList<Booking>> GetWaitlistQueueAsync(
        Guid sessionId,
        CancellationToken ct = default) =>
        await db.Bookings
            .Where(b => b.SessionId == sessionId && b.Status == BookingStatus.Waitlisted)
            .OrderBy(b => b.BookedAt)
            .ThenBy(b => b.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Booking>> GetWaitlistedBookingsByMemberAsync(
        Guid memberId,
        CancellationToken ct = default) =>
        await db.Bookings.AsNoTracking()
            .Where(b => b.MemberId == memberId && b.Status == BookingStatus.Waitlisted)
            .OrderBy(b => b.BookedAt)
            .ToListAsync(ct);

    public Task<bool> HasActiveMembershipOnAsync(
        Guid memberId,
        DateOnly sessionDate,
        CancellationToken ct = default) =>
        db.Memberships.AsNoTracking().AnyAsync(
            m => m.MemberId == memberId
                && m.Status == MembershipStatus.Active
                && m.StartDate <= sessionDate
                && m.EndDate >= sessionDate,
            ct);

    public Task<bool> HasOverlappingActiveBookingAsync(
        Guid memberId,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        Guid excludeSessionId,
        CancellationToken ct = default)
    {
        var startUtc = startsAt.ToUniversalTime();
        var endUtc = endsAt.ToUniversalTime();

        return (
            from b in db.Bookings.AsNoTracking()
            join s in db.ClassSessions.AsNoTracking() on b.SessionId equals s.Id
            where b.MemberId == memberId
                && b.SessionId != excludeSessionId
                && (b.Status == BookingStatus.Booked || b.Status == BookingStatus.CheckedIn)
                && s.StartsAt < endUtc
                && s.EndsAt > startUtc
            select b.Id
        ).AnyAsync(ct);
    }

    public async Task<IReadOnlyDictionary<Guid, Member>> GetMembersByIdsAsync(
        IEnumerable<Guid> memberIds,
        CancellationToken ct = default)
    {
        var ids = memberIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, Member>();
        }

        return await db.Members.AsNoTracking()
            .Where(m => ids.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, ct);
    }

    public Task AddBookingAsync(Booking booking, CancellationToken ct = default) =>
        db.Bookings.AddAsync(booking, ct).AsTask();
}

public sealed class AdminReportRepository(GymHubDbContext db) : IAdminReportRepository
{
    public async Task<IReadOnlyList<ClassAttendanceReportItemDto>> GetAttendanceReportAsync(
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        CancellationToken ct = default)
    {
        var classTypes = await db.ClassTypes.AsNoTracking().ToListAsync(ct);

        var sessionsQuery = db.ClassSessions.AsNoTracking().AsQueryable();
        if (from.HasValue)
        {
            var fromUtc = from.Value.ToUniversalTime();
            sessionsQuery = sessionsQuery.Where(s => s.StartsAt >= fromUtc);
        }

        if (to.HasValue)
        {
            var toUtc = to.Value.ToUniversalTime();
            sessionsQuery = sessionsQuery.Where(s => s.StartsAt <= toUtc);
        }

        var sessions = await sessionsQuery.ToListAsync(ct);
        var sessionIds = sessions.Select(s => s.Id).ToHashSet();

        var bookings = sessionIds.Count == 0
            ? []
            : await db.Bookings.AsNoTracking()
                .Where(b => sessionIds.Contains(b.SessionId))
                .ToListAsync(ct);

        var bookingsBySession = bookings.GroupBy(b => b.SessionId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var report = new List<ClassAttendanceReportItemDto>(classTypes.Count);
        foreach (var type in classTypes.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase))
        {
            var typeSessions = sessions.Where(s => s.ClassTypeId == type.Id).ToList();
            var totalSessions = typeSessions.Count;
            var totalCapacity = typeSessions.Sum(s => s.Capacity);

            var typeBookings = typeSessions
                .SelectMany(s => bookingsBySession.TryGetValue(s.Id, out var list) ? list : [])
                .ToList();

            var booked = typeBookings.Count(b => b.Status == BookingStatus.Booked);
            var waitlisted = typeBookings.Count(b => b.Status == BookingStatus.Waitlisted);
            var checkedIn = typeBookings.Count(b => b.Status == BookingStatus.CheckedIn);
            var noShow = typeBookings.Count(b => b.Status == BookingStatus.NoShow);
            var cancelled = typeBookings.Count(b => b.Status == BookingStatus.Cancelled);

            var fillRate = totalCapacity > 0
                ? Math.Round((double)(booked + checkedIn) / totalCapacity * 100.0, 1)
                : 0.0;

            report.Add(new ClassAttendanceReportItemDto(
                type.Id,
                type.Name,
                type.Slug,
                totalSessions,
                totalCapacity,
                booked,
                waitlisted,
                checkedIn,
                noShow,
                cancelled,
                fillRate));
        }

        return report;
    }
}
