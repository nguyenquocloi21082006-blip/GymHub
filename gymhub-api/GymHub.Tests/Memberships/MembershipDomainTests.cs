using GymHub.Domain.Entities;
using GymHub.Domain.Enums;
using GymHub.Domain.Exceptions;
using GymHub.Domain.Factories;
using GymHub.Domain.Pricing;

namespace GymHub.Tests.Memberships;

public sealed class MembershipDomainTests
{
    private static MembershipPlan SampleMonthlyPlan() =>
        MembershipFactory.CreatePlan("Gói 1 Tháng Cơ Bản", durationDays: 30, price: 500_000m);

    [Fact]
    public void PricingStrategy_StandardAndStudent_CalculateExpectedPrices()
    {
        var plan = SampleMonthlyPlan();
        var standard = PricingStrategyResolver.Resolve(null);
        var student = PricingStrategyResolver.Resolve("  sinhvien ");

        Assert.Equal("STANDARD", standard.PolicyCode);
        Assert.Equal(500_000m, standard.CalculatePrice(plan));

        Assert.Equal("SINHVIEN", student.PolicyCode);
        Assert.Equal(400_000m, student.CalculatePrice(plan));
    }

    [Fact]
    public void PricingStrategyResolver_WithUnknownPromoCode_ThrowsDomainException()
    {
        var ex = Assert.Throws<DomainException>(() => PricingStrategyResolver.Resolve("VIP99"));
        Assert.Contains("SINHVIEN", ex.Message);
    }

    [Theory]
    [InlineData("", 30, 500000)]
    [InlineData("A", 30, 500000)]
    [InlineData("Gói Hợp Lệ", 0, 500000)]
    [InlineData("Gói Hợp Lệ", -10, 500000)]
    [InlineData("Gói Hợp Lệ", 30, -1)]
    public void MembershipFactory_CreatePlan_WithInvalidInputs_ThrowsDomainException(
        string name,
        int durationDays,
        decimal price)
    {
        Assert.Throws<DomainException>(() => MembershipFactory.CreatePlan(name, durationDays, price));
    }

    [Fact]
    public void MembershipFactory_Create_ProducesPendingPaymentWithDiscountedPrice()
    {
        var memberId = Guid.NewGuid();
        var plan = SampleMonthlyPlan();
        var today = new DateOnly(2026, 12, 23);
        var now = new DateTimeOffset(2026, 12, 23, 8, 0, 0, TimeSpan.Zero);

        var membership = MembershipFactory.Create(
            memberId,
            plan,
            today,
            new StudentPricingStrategy(),
            now);

        Assert.Equal(memberId, membership.MemberId);
        Assert.Equal(plan.Id, membership.PlanId);
        Assert.Equal(MembershipStatus.PendingPayment, membership.Status);
        Assert.Equal(400_000m, membership.FinalPrice);
        Assert.Equal(new DateOnly(2026, 12, 23), membership.StartDate);
        Assert.Equal(new DateOnly(2027, 1, 21), membership.EndDate);
    }

    [Fact]
    public void Membership_Activate_TransitionsFromPendingToActive_AndRejectsSecondActivation()
    {
        var plan = SampleMonthlyPlan();
        var membership = MembershipFactory.Create(
            Guid.NewGuid(),
            plan,
            new DateOnly(2026, 12, 20));

        // Admin xác nhận thu tiền vào ngày 23/12/2026
        var confirmDate = new DateOnly(2026, 12, 23);
        membership.Activate(confirmDate, plan.DurationDays);

        Assert.Equal(MembershipStatus.Active, membership.Status);
        Assert.Equal(new DateOnly(2026, 12, 23), membership.StartDate);
        Assert.Equal(new DateOnly(2027, 1, 21), membership.EndDate);

        // Kích hoạt lại gói đã Active phải ném lỗi 400 DomainException và giữ nguyên trạng thái
        Assert.Throws<DomainException>(() => membership.Activate(new DateOnly(2026, 12, 25), plan.DurationDays));
        Assert.Equal(MembershipStatus.Active, membership.Status);
        Assert.Equal(new DateOnly(2027, 1, 21), membership.EndDate);
    }

    [Fact]
    public void Membership_IsValidOn_EnforcesActiveStatusAndSessionDateBoundary_ForQT1()
    {
        // Minh chứng ca biên QT1 trong PHAN-TICH-NGUOI-A:
        // Hôm nay ngày 19, gói còn hiệu lực đến ngày 20 -> đặt buổi ngày 20 hợp lệ, buổi ngày 21 bị từ chối.
        var twoDayPlan = MembershipFactory.CreatePlan("Gói 2 Ngày Thử", durationDays: 2, price: 50_000m);
        var membership = MembershipFactory.Create(Guid.NewGuid(), twoDayPlan, new DateOnly(2026, 12, 19));

        // Khi chưa xác nhận thanh toán (PendingPayment) -> chưa có quyền đặt lớp dù đúng ngày
        Assert.False(membership.IsValidOn(new DateOnly(2026, 12, 19)));

        // Sau khi Admin xác nhận ngày 19 -> hạn gói là 19/12 đến hết 20/12
        membership.Activate(new DateOnly(2026, 12, 19), twoDayPlan.DurationDays);

        Assert.True(membership.IsValidOn(new DateOnly(2026, 12, 19)));
        Assert.True(membership.IsValidOn(new DateOnly(2026, 12, 20)));
        Assert.False(membership.IsValidOn(new DateOnly(2026, 12, 21)));
    }

    [Fact]
    public void Membership_ExtendBy_AndMarkAsExtendedInto_ExtendEndDateAndKeepHistory()
    {
        var annualPlan = MembershipFactory.CreatePlan("Gói 12 Tháng VIP", durationDays: 365, price: 4_800_000m);
        var active = MembershipFactory.Create(Guid.NewGuid(), annualPlan, new DateOnly(2026, 12, 31));
        active.Activate(new DateOnly(2026, 12, 31), annualPlan.DurationDays);

        var renewal = MembershipFactory.Create(
            active.MemberId,
            annualPlan,
            active.EndDate.AddDays(1),
            extendedIntoMembershipId: active.Id);

        var extensionStart = active.ExtendBy(annualPlan.DurationDays);
        renewal.MarkAsExtendedInto(active.Id, extensionStart, annualPlan.DurationDays);

        Assert.Equal(new DateOnly(2027, 12, 31), extensionStart);
        Assert.Equal(new DateOnly(2026, 12, 31), active.StartDate);
        Assert.Equal(new DateOnly(2028, 12, 29), active.EndDate);
        Assert.Equal(MembershipStatus.Active, active.Status);

        Assert.Equal(MembershipStatus.Extended, renewal.Status);
        Assert.Equal(active.Id, renewal.ExtendedIntoMembershipId);
        Assert.Equal(new DateOnly(2027, 12, 31), renewal.StartDate);
        Assert.Equal(new DateOnly(2028, 12, 29), renewal.EndDate);

        // Đơn đã chuyển sang Extended không thể gọi ExtendBy hoặc MarkAsExtendedInto lại
        Assert.Throws<DomainException>(() => renewal.ExtendBy(30));
        Assert.Throws<DomainException>(() => renewal.MarkAsExtendedInto(active.Id, extensionStart, 365));
    }
}
