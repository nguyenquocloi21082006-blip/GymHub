using GymHub.Domain.Entities;

namespace GymHub.Application.DTOs.Memberships;

public sealed record MembershipPlanDto(
    string Id,
    string Name,
    int DurationDays,
    decimal Price,
    string? Description)
{
    public static MembershipPlanDto FromEntity(MembershipPlan plan) =>
        new(
            Id: plan.Id.ToString(),
            Name: plan.Name,
            DurationDays: plan.DurationDays,
            Price: plan.Price,
            Description: plan.Description);
}

public sealed record CreateMembershipPlanRequest(
    string Name,
    int DurationDays,
    decimal Price,
    string? Description = null);

public sealed record PurchaseMembershipRequest(
    Guid PlanId,
    string? PromoCode = null);

public sealed record MembershipWithDetails(
    Membership Membership,
    MembershipPlan Plan,
    Member Member);

public sealed record MembershipDto(
    string Id,
    string MemberId,
    string MemberName,
    string MemberEmail,
    string PlanId,
    string PlanName,
    int DurationDays,
    string StartDate,
    string EndDate,
    decimal FinalPrice,
    string Status,
    string CreatedAt,
    string? ExtendedIntoMembershipId = null)
{
    public static MembershipDto FromDetails(MembershipWithDetails details, DateOnly today)
    {
        var effectiveStatus = details.Membership.GetEffectiveStatus(today);
        var spanDays = details.Membership.EndDate.DayNumber - details.Membership.StartDate.DayNumber + 1;
        var durationDays = spanDays > 0 ? spanDays : details.Plan.DurationDays;

        return new MembershipDto(
            Id: details.Membership.Id.ToString(),
            MemberId: details.Member.Id.ToString(),
            MemberName: details.Member.FullName,
            MemberEmail: details.Member.Email,
            PlanId: details.Plan.Id.ToString(),
            PlanName: details.Plan.Name,
            DurationDays: durationDays,
            StartDate: details.Membership.StartDate.ToString("yyyy-MM-dd"),
            EndDate: details.Membership.EndDate.ToString("yyyy-MM-dd"),
            FinalPrice: details.Membership.FinalPrice,
            Status: effectiveStatus.ToString(),
            CreatedAt: details.Membership.CreatedAt.ToString("O"),
            ExtendedIntoMembershipId: details.Membership.ExtendedIntoMembershipId?.ToString());
    }
}
