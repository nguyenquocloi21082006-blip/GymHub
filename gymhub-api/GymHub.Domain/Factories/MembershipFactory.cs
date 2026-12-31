using GymHub.Domain.Entities;
using GymHub.Domain.Enums;
using GymHub.Domain.Exceptions;
using GymHub.Domain.Pricing;

namespace GymHub.Domain.Factories;

public static class MembershipFactory
{
    public static MembershipPlan CreatePlan(
        string? name,
        int durationDays,
        decimal price,
        string? description = null)
    {
        var trimmedName = name?.Trim() ?? string.Empty;
        if (trimmedName.Length < 2)
        {
            throw new DomainException("Tên loại gói tập tối thiểu 2 ký tự.");
        }

        if (trimmedName.Length > 100)
        {
            throw new DomainException("Tên loại gói tập không vượt quá 100 ký tự.");
        }

        if (durationDays <= 0)
        {
            throw new DomainException("Thời hạn gói phải lớn hơn 0 ngày.");
        }

        if (price < 0)
        {
            throw new DomainException("Giá gói tập không được âm.");
        }

        return new MembershipPlan
        {
            Id = Guid.NewGuid(),
            Name = trimmedName,
            DurationDays = durationDays,
            Price = Math.Round(price, 0, MidpointRounding.AwayFromZero),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim()
        };
    }

    public static Membership Create(
        Guid memberId,
        MembershipPlan plan,
        DateOnly startDate,
        IPricingStrategy? pricingStrategy = null,
        DateTimeOffset? createdAt = null,
        Guid? extendedIntoMembershipId = null)
    {
        if (memberId == Guid.Empty)
        {
            throw new DomainException("Mã hội viên không hợp lệ.");
        }

        ArgumentNullException.ThrowIfNull(plan);

        if (plan.DurationDays <= 0)
        {
            throw new DomainException("Thời hạn gói phải lớn hơn 0 ngày.");
        }

        var strategy = pricingStrategy ?? new StandardPricingStrategy();
        var finalPrice = strategy.CalculatePrice(plan);
        if (finalPrice < 0)
        {
            throw new DomainException("Giá thanh toán cuối cùng không hợp lệ.");
        }

        return new Membership
        {
            Id = Guid.NewGuid(),
            MemberId = memberId,
            PlanId = plan.Id,
            StartDate = startDate,
            EndDate = startDate.AddDays(plan.DurationDays - 1),
            FinalPrice = finalPrice,
            Status = MembershipStatus.PendingPayment,
            CreatedAt = createdAt ?? DateTimeOffset.UtcNow,
            ExtendedIntoMembershipId = extendedIntoMembershipId
        };
    }
}
