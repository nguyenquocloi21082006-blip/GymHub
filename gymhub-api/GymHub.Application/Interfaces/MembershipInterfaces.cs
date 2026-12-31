using GymHub.Application.DTOs.Memberships;
using GymHub.Domain.Entities;
using GymHub.Domain.Enums;

namespace GymHub.Application.Interfaces;

public interface IMembershipPlanRepository
{
    Task<IReadOnlyList<MembershipPlan>> GetAllAsync(CancellationToken ct = default);
    Task<MembershipPlan?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default);
    Task AddAsync(MembershipPlan plan, CancellationToken ct = default);
}

public interface IMembershipRepository
{
    Task<MembershipWithDetails?> GetWithDetailsByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<MembershipWithDetails>> GetByMemberIdAsync(Guid memberId, CancellationToken ct = default);
    Task<IReadOnlyList<Membership>> GetTrackedByMemberIdAsync(Guid memberId, CancellationToken ct = default);
    Task<IReadOnlyList<MembershipWithDetails>> GetAllWithDetailsAsync(
        MembershipStatus? status = null,
        CancellationToken ct = default);
    Task AddAsync(Membership membership, CancellationToken ct = default);
}
