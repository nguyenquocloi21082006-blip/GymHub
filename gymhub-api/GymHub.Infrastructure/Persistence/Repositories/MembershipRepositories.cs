using GymHub.Application.DTOs.Memberships;
using GymHub.Application.Interfaces;
using GymHub.Domain.Entities;
using GymHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GymHub.Infrastructure.Persistence.Repositories;

public sealed class MembershipPlanRepository(GymHubDbContext db) : IMembershipPlanRepository
{
    public async Task<IReadOnlyList<MembershipPlan>> GetAllAsync(CancellationToken ct = default) =>
        await db.MembershipPlans
            .AsNoTracking()
            .OrderBy(p => p.DurationDays)
            .ThenBy(p => p.Price)
            .ToListAsync(ct);

    public Task<MembershipPlan?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.MembershipPlans.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default)
    {
        var normalized = name.Trim().ToLower();
        return db.MembershipPlans.AnyAsync(p => p.Name.ToLower() == normalized, ct);
    }

    public Task AddAsync(MembershipPlan plan, CancellationToken ct = default) =>
        db.MembershipPlans.AddAsync(plan, ct).AsTask();
}

public sealed class MembershipRepository(GymHubDbContext db) : IMembershipRepository
{
    public async Task<MembershipWithDetails?> GetWithDetailsByIdAsync(Guid id, CancellationToken ct = default)
    {
        var row = await (
            from m in db.Memberships
            join p in db.MembershipPlans on m.PlanId equals p.Id
            join u in db.Members on m.MemberId equals u.Id
            where m.Id == id
            select new { Membership = m, Plan = p, Member = u }
        ).FirstOrDefaultAsync(ct);

        return row is null ? null : new MembershipWithDetails(row.Membership, row.Plan, row.Member);
    }

    public async Task<IReadOnlyList<MembershipWithDetails>> GetByMemberIdAsync(
        Guid memberId,
        CancellationToken ct = default)
    {
        var rows = await (
            from m in db.Memberships.AsNoTracking()
            join p in db.MembershipPlans.AsNoTracking() on m.PlanId equals p.Id
            join u in db.Members.AsNoTracking() on m.MemberId equals u.Id
            where m.MemberId == memberId
            orderby m.CreatedAt descending
            select new MembershipWithDetails(m, p, u)
        ).ToListAsync(ct);

        return rows;
    }

    public async Task<IReadOnlyList<Membership>> GetTrackedByMemberIdAsync(
        Guid memberId,
        CancellationToken ct = default) =>
        await db.Memberships
            .Where(m => m.MemberId == memberId)
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<MembershipWithDetails>> GetAllWithDetailsAsync(
        MembershipStatus? status = null,
        CancellationToken ct = default)
    {
        var query =
            from m in db.Memberships.AsNoTracking()
            join p in db.MembershipPlans.AsNoTracking() on m.PlanId equals p.Id
            join u in db.Members.AsNoTracking() on m.MemberId equals u.Id
            select new { Membership = m, Plan = p, Member = u };

        if (status.HasValue)
        {
            var filterStatus = status.Value;
            query = query.Where(x => x.Membership.Status == filterStatus);
        }

        var rows = await query
            .OrderByDescending(x => x.Membership.CreatedAt)
            .ToListAsync(ct);

        return rows.Select(x => new MembershipWithDetails(x.Membership, x.Plan, x.Member)).ToList();
    }

    public Task AddAsync(Membership membership, CancellationToken ct = default) =>
        db.Memberships.AddAsync(membership, ct).AsTask();
}
