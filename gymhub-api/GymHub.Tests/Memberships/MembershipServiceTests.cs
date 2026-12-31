using GymHub.Application.DTOs.Memberships;
using GymHub.Application.Interfaces;
using GymHub.Application.Services;
using GymHub.Domain.Entities;
using GymHub.Domain.Enums;
using GymHub.Domain.Exceptions;
using Moq;

namespace GymHub.Tests.Memberships;

public sealed class MembershipServiceTests
{
    private sealed class FixedTimeProvider(DateTimeOffset fixedUtcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => fixedUtcNow;
    }

    private readonly Mock<IMembershipPlanRepository> _planRepo = new();
    private readonly Mock<IMembershipRepository> _membershipRepo = new();
    private readonly Mock<IMemberRepository> _memberRepo = new();
    private readonly Mock<IUnitOfWork> _uow = new();

    // 2026-12-23 08:00 UTC == 2026-12-23 15:00 +07:00 (ngày Việt Nam: 2026-12-23)
    private readonly TimeProvider _clock = new FixedTimeProvider(
        new DateTimeOffset(2026, 12, 23, 8, 0, 0, TimeSpan.Zero));

    private MembershipService CreateSut() =>
        new(_planRepo.Object, _membershipRepo.Object, _memberRepo.Object, _uow.Object, _clock);

    [Fact]
    public async Task CreatePlanAsync_WhenNameIsUnique_SavesAndReturnsPlanDto()
    {
        _planRepo.Setup(r => r.ExistsByNameAsync("Gói Tháng Sinh Viên", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var sut = CreateSut();
        var result = await sut.CreatePlanAsync(
            new CreateMembershipPlanRequest("  Gói Tháng Sinh Viên  ", 30, 450_000m, "Ưu đãi sinh viên"));

        Assert.Equal("Gói Tháng Sinh Viên", result.Name);
        Assert.Equal(30, result.DurationDays);
        Assert.Equal(450_000m, result.Price);

        _planRepo.Verify(
            r => r.AddAsync(It.Is<MembershipPlan>(p => p.Name == "Gói Tháng Sinh Viên"), It.IsAny<CancellationToken>()),
            Times.Once);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreatePlanAsync_WhenDuplicateNameExists_ThrowsConflictException()
    {
        _planRepo.Setup(r => r.ExistsByNameAsync("Gói 1 Tháng Cơ Bản", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var sut = CreateSut();

        await Assert.ThrowsAsync<ConflictException>(() =>
            sut.CreatePlanAsync(new CreateMembershipPlanRequest("Gói 1 Tháng Cơ Bản", 30, 500_000m)));
    }

    [Fact]
    public async Task PurchaseAsync_WithStudentPromo_CreatesPendingPaymentMembershipForAn()
    {
        var anId = Guid.NewGuid();
        var planId = Guid.NewGuid();

        var an = new Member
        {
            Id = anId,
            FullName = "Nguyễn Văn An",
            Email = "an.nguyen@gymhub.vn",
            PasswordHash = "hashed",
            Role = UserRole.Member,
            CreatedAt = DateTimeOffset.UtcNow
        };

        var plan = new MembershipPlan
        {
            Id = planId,
            Name = "Gói 1 Tháng Cơ Bản",
            DurationDays = 30,
            Price = 500_000m
        };

        _memberRepo.Setup(r => r.GetByIdAsync(anId, It.IsAny<CancellationToken>())).ReturnsAsync(an);
        _planRepo.Setup(r => r.GetByIdAsync(planId, It.IsAny<CancellationToken>())).ReturnsAsync(plan);

        var sut = CreateSut();
        var dto = await sut.PurchaseAsync(anId, new PurchaseMembershipRequest(planId, "SINHVIEN"));

        Assert.Equal("PendingPayment", dto.Status);
        Assert.Equal(400_000m, dto.FinalPrice);
        Assert.Equal("Nguyễn Văn An", dto.MemberName);
        Assert.Equal("Gói 1 Tháng Cơ Bản", dto.PlanName);
        Assert.Equal("2026-12-23", dto.StartDate);
        Assert.Equal("2027-01-21", dto.EndDate);

        _membershipRepo.Verify(
            r => r.AddAsync(
                It.Is<Membership>(m =>
                    m.MemberId == anId &&
                    m.PlanId == planId &&
                    m.Status == MembershipStatus.PendingPayment &&
                    m.FinalPrice == 400_000m),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PurchaseAsync_WhenPlanDoesNotExist_ThrowsNotFoundDomainException()
    {
        var anId = Guid.NewGuid();
        var missingPlanId = Guid.NewGuid();

        _memberRepo.Setup(r => r.GetByIdAsync(anId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Member
            {
                Id = anId,
                FullName = "Nguyễn Văn An",
                Email = "an.nguyen@gymhub.vn",
                PasswordHash = "hashed"
            });
        _planRepo.Setup(r => r.GetByIdAsync(missingPlanId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((MembershipPlan?)null);

        var sut = CreateSut();

        await Assert.ThrowsAsync<NotFoundDomainException>(() =>
            sut.PurchaseAsync(anId, new PurchaseMembershipRequest(missingPlanId)));
    }

    [Fact]
    public async Task ConfirmPaymentAsync_WhenPending_TransitionsToActiveAndUpdatesValidityDates()
    {
        var membershipId = Guid.NewGuid();
        var an = new Member
        {
            Id = Guid.NewGuid(),
            FullName = "Nguyễn Văn An",
            Email = "an.nguyen@gymhub.vn",
            PasswordHash = "hashed"
        };
        var plan = new MembershipPlan
        {
            Id = Guid.NewGuid(),
            Name = "Gói 1 Tháng Cơ Bản",
            DurationDays = 30,
            Price = 500_000m
        };
        var membership = new Membership
        {
            Id = membershipId,
            MemberId = an.Id,
            PlanId = plan.Id,
            StartDate = new DateOnly(2026, 12, 20),
            EndDate = new DateOnly(2027, 1, 18),
            FinalPrice = 400_000m,
            Status = MembershipStatus.PendingPayment,
            CreatedAt = new DateTimeOffset(2026, 12, 20, 3, 0, 0, TimeSpan.Zero)
        };

        _membershipRepo.Setup(r => r.GetWithDetailsByIdAsync(membershipId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MembershipWithDetails(membership, plan, an));

        var sut = CreateSut();
        var confirmed = await sut.ConfirmPaymentAsync(membershipId);

        Assert.Equal("Active", confirmed.Status);
        Assert.Equal("2026-12-23", confirmed.StartDate);
        Assert.Equal("2027-01-21", confirmed.EndDate);
        Assert.Equal(MembershipStatus.Active, membership.Status);

        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ConfirmPaymentAsync_WhenAlreadyActive_ThrowsDomainExceptionAndDoesNotSave()
    {
        var membershipId = Guid.NewGuid();
        var an = new Member
        {
            Id = Guid.NewGuid(),
            FullName = "Nguyễn Văn An",
            Email = "an.nguyen@gymhub.vn",
            PasswordHash = "hashed"
        };
        var plan = new MembershipPlan
        {
            Id = Guid.NewGuid(),
            Name = "Gói 1 Tháng Cơ Bản",
            DurationDays = 30,
            Price = 500_000m
        };
        var activeMembership = new Membership
        {
            Id = membershipId,
            MemberId = an.Id,
            PlanId = plan.Id,
            StartDate = new DateOnly(2026, 12, 10),
            EndDate = new DateOnly(2027, 1, 8),
            FinalPrice = 500_000m,
            Status = MembershipStatus.Active,
            CreatedAt = DateTimeOffset.UtcNow
        };

        _membershipRepo.Setup(r => r.GetWithDetailsByIdAsync(membershipId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MembershipWithDetails(activeMembership, plan, an));

        var sut = CreateSut();

        await Assert.ThrowsAsync<DomainException>(() => sut.ConfirmPaymentAsync(membershipId));
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task PurchaseAsync_WhenPendingPaymentAlreadyExists_ThrowsConflictException()
    {
        var anId = Guid.NewGuid();
        var planId = Guid.NewGuid();
        var an = new Member { Id = anId, FullName = "Nguyễn Văn An", Email = "an@gymhub.vn", PasswordHash = "h" };
        var plan = new MembershipPlan { Id = planId, Name = "Gói 12 Tháng VIP", DurationDays = 365, Price = 4_800_000m };
        var pending = new Membership
        {
            Id = Guid.NewGuid(),
            MemberId = anId,
            PlanId = planId,
            StartDate = new DateOnly(2026, 12, 23),
            EndDate = new DateOnly(2027, 12, 22),
            FinalPrice = 4_800_000m,
            Status = MembershipStatus.PendingPayment,
            CreatedAt = DateTimeOffset.UtcNow
        };

        _memberRepo.Setup(r => r.GetByIdAsync(anId, It.IsAny<CancellationToken>())).ReturnsAsync(an);
        _planRepo.Setup(r => r.GetByIdAsync(planId, It.IsAny<CancellationToken>())).ReturnsAsync(plan);
        _membershipRepo.Setup(r => r.GetByMemberIdAsync(anId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new MembershipWithDetails(pending, plan, an)]);

        var sut = CreateSut();

        await Assert.ThrowsAsync<ConflictException>(() =>
            sut.PurchaseAsync(anId, new PurchaseMembershipRequest(planId)));
        _membershipRepo.Verify(r => r.AddAsync(It.IsAny<Membership>(), It.IsAny<CancellationToken>()), Times.Never);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task PurchaseAsync_WhenActiveExistsAndNotExtendedYet_CreatesStackedPendingRenewal()
    {
        var anId = Guid.NewGuid();
        var planId = Guid.NewGuid();
        var activeId = Guid.NewGuid();
        var an = new Member { Id = anId, FullName = "Nguyễn Văn An", Email = "an@gymhub.vn", PasswordHash = "h" };
        var plan = new MembershipPlan { Id = planId, Name = "Gói 12 Tháng VIP", DurationDays = 365, Price = 4_800_000m };
        var active = new Membership
        {
            Id = activeId,
            MemberId = anId,
            PlanId = planId,
            StartDate = new DateOnly(2026, 12, 23),
            EndDate = new DateOnly(2027, 12, 22),
            FinalPrice = 4_800_000m,
            Status = MembershipStatus.Active,
            CreatedAt = DateTimeOffset.UtcNow
        };

        _memberRepo.Setup(r => r.GetByIdAsync(anId, It.IsAny<CancellationToken>())).ReturnsAsync(an);
        _planRepo.Setup(r => r.GetByIdAsync(planId, It.IsAny<CancellationToken>())).ReturnsAsync(plan);
        _membershipRepo.Setup(r => r.GetByMemberIdAsync(anId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new MembershipWithDetails(active, plan, an)]);

        var sut = CreateSut();
        var dto = await sut.PurchaseAsync(anId, new PurchaseMembershipRequest(planId));

        Assert.Equal("PendingPayment", dto.Status);
        Assert.Equal(activeId.ToString(), dto.ExtendedIntoMembershipId);
        Assert.Equal("2027-12-23", dto.StartDate);
        Assert.Equal("2028-12-21", dto.EndDate);
        Assert.Equal(365, dto.DurationDays);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PurchaseAsync_WhenActiveAlreadyExtendedOnce_ThrowsConflictException()
    {
        var anId = Guid.NewGuid();
        var planId = Guid.NewGuid();
        var activeId = Guid.NewGuid();
        var an = new Member { Id = anId, FullName = "Nguyễn Văn An", Email = "an@gymhub.vn", PasswordHash = "h" };
        var plan = new MembershipPlan { Id = planId, Name = "Gói 12 Tháng VIP", DurationDays = 365, Price = 4_800_000m };
        var active = new Membership
        {
            Id = activeId,
            MemberId = anId,
            PlanId = planId,
            StartDate = new DateOnly(2026, 12, 23),
            EndDate = new DateOnly(2028, 12, 21),
            FinalPrice = 4_800_000m,
            Status = MembershipStatus.Active,
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-1)
        };
        var extendedRecord = new Membership
        {
            Id = Guid.NewGuid(),
            MemberId = anId,
            PlanId = planId,
            StartDate = new DateOnly(2027, 12, 23),
            EndDate = new DateOnly(2028, 12, 21),
            FinalPrice = 4_800_000m,
            Status = MembershipStatus.Extended,
            ExtendedIntoMembershipId = activeId,
            CreatedAt = DateTimeOffset.UtcNow
        };

        _memberRepo.Setup(r => r.GetByIdAsync(anId, It.IsAny<CancellationToken>())).ReturnsAsync(an);
        _planRepo.Setup(r => r.GetByIdAsync(planId, It.IsAny<CancellationToken>())).ReturnsAsync(plan);
        _membershipRepo.Setup(r => r.GetByMemberIdAsync(anId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new MembershipWithDetails(extendedRecord, plan, an),
                new MembershipWithDetails(active, plan, an)
            ]);

        var sut = CreateSut();

        await Assert.ThrowsAsync<ConflictException>(() =>
            sut.PurchaseAsync(anId, new PurchaseMembershipRequest(planId)));
        _membershipRepo.Verify(r => r.AddAsync(It.IsAny<Membership>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ConfirmPaymentAsync_WhenMemberHasActiveMembership_ExtendsActiveEndDateDirectlyAndMarksOrderExtended()
    {
        var activeId = Guid.NewGuid();
        var renewalId = Guid.NewGuid();
        var an = new Member { Id = Guid.NewGuid(), FullName = "Nguyễn Văn An", Email = "an@gymhub.vn", PasswordHash = "h" };
        var plan = new MembershipPlan { Id = Guid.NewGuid(), Name = "Gói 12 Tháng VIP", DurationDays = 365, Price = 4_800_000m };
        var active = new Membership
        {
            Id = activeId,
            MemberId = an.Id,
            PlanId = plan.Id,
            StartDate = new DateOnly(2026, 12, 23),
            EndDate = new DateOnly(2027, 12, 22),
            FinalPrice = 4_800_000m,
            Status = MembershipStatus.Active,
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-1)
        };
        var renewal = new Membership
        {
            Id = renewalId,
            MemberId = an.Id,
            PlanId = plan.Id,
            StartDate = new DateOnly(2027, 12, 23),
            EndDate = new DateOnly(2028, 12, 21),
            FinalPrice = 4_800_000m,
            Status = MembershipStatus.PendingPayment,
            ExtendedIntoMembershipId = activeId,
            CreatedAt = DateTimeOffset.UtcNow
        };

        _membershipRepo.Setup(r => r.GetWithDetailsByIdAsync(renewalId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MembershipWithDetails(renewal, plan, an));
        _membershipRepo.Setup(r => r.GetTrackedByMemberIdAsync(an.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([renewal, active]);

        var sut = CreateSut();
        var confirmed = await sut.ConfirmPaymentAsync(renewalId);

        Assert.Equal("Extended", confirmed.Status);
        Assert.Equal(activeId.ToString(), confirmed.ExtendedIntoMembershipId);
        Assert.Equal("2027-12-23", confirmed.StartDate);
        Assert.Equal("2028-12-21", confirmed.EndDate);

        // Gói Active cũ được cộng dồn trực tiếp EndDate thêm 365 ngày
        Assert.Equal(MembershipStatus.Active, active.Status);
        Assert.Equal(new DateOnly(2026, 12, 23), active.StartDate);
        Assert.Equal(new DateOnly(2028, 12, 21), active.EndDate);

        Assert.Equal(MembershipStatus.Extended, renewal.Status);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ConfirmPaymentAsync_WhenOriginalActiveAlreadyExpired_ActivatesNormallyFromToday()
    {
        var expiredId = Guid.NewGuid();
        var pendingId = Guid.NewGuid();
        var an = new Member { Id = Guid.NewGuid(), FullName = "Nguyễn Văn An", Email = "an@gymhub.vn", PasswordHash = "h" };
        var plan = new MembershipPlan { Id = Guid.NewGuid(), Name = "Gói 1 Tháng Cơ Bản", DurationDays = 30, Price = 500_000m };
        var expiredActive = new Membership
        {
            Id = expiredId,
            MemberId = an.Id,
            PlanId = plan.Id,
            StartDate = new DateOnly(2026, 11, 20),
            EndDate = new DateOnly(2026, 12, 19),
            FinalPrice = 500_000m,
            Status = MembershipStatus.Active,
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-33)
        };
        var pending = new Membership
        {
            Id = pendingId,
            MemberId = an.Id,
            PlanId = plan.Id,
            StartDate = new DateOnly(2026, 12, 20),
            EndDate = new DateOnly(2027, 1, 18),
            FinalPrice = 500_000m,
            Status = MembershipStatus.PendingPayment,
            ExtendedIntoMembershipId = expiredId,
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-4)
        };

        _membershipRepo.Setup(r => r.GetWithDetailsByIdAsync(pendingId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MembershipWithDetails(pending, plan, an));
        _membershipRepo.Setup(r => r.GetTrackedByMemberIdAsync(an.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([pending, expiredActive]);

        var sut = CreateSut();
        var confirmed = await sut.ConfirmPaymentAsync(pendingId);

        Assert.Equal("Active", confirmed.Status);
        Assert.Null(confirmed.ExtendedIntoMembershipId);
        Assert.Equal("2026-12-23", confirmed.StartDate);
        Assert.Equal("2027-01-21", confirmed.EndDate);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
