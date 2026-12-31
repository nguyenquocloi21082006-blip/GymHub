using GymHub.Application.DTOs.Memberships;
using GymHub.Application.Interfaces;
using GymHub.Domain.Enums;
using GymHub.Domain.Exceptions;
using GymHub.Domain.Factories;
using GymHub.Domain.Pricing;

namespace GymHub.Application.Services;

public interface IMembershipService
{
    Task<IReadOnlyList<MembershipPlanDto>> GetPlansAsync(CancellationToken ct = default);
    Task<MembershipPlanDto> CreatePlanAsync(CreateMembershipPlanRequest request, CancellationToken ct = default);
    Task<MembershipDto> PurchaseAsync(Guid memberId, PurchaseMembershipRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<MembershipDto>> GetMemberMembershipsAsync(Guid memberId, CancellationToken ct = default);
    Task<IReadOnlyList<MembershipDto>> GetAdminMembershipsAsync(string? statusFilter = null, CancellationToken ct = default);
    Task<MembershipDto> ConfirmPaymentAsync(Guid membershipId, CancellationToken ct = default);
}

public sealed class MembershipService(
    IMembershipPlanRepository planRepository,
    IMembershipRepository membershipRepository,
    IMemberRepository memberRepository,
    IUnitOfWork unitOfWork,
    TimeProvider? timeProvider = null) : IMembershipService
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    private readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;

    public async Task<IReadOnlyList<MembershipPlanDto>> GetPlansAsync(CancellationToken ct = default)
    {
        var plans = await planRepository.GetAllAsync(ct);
        return plans.Select(MembershipPlanDto.FromEntity).ToList();
    }

    public async Task<MembershipPlanDto> CreatePlanAsync(
        CreateMembershipPlanRequest request,
        CancellationToken ct = default)
    {
        var plan = MembershipFactory.CreatePlan(
            request.Name,
            request.DurationDays,
            request.Price,
            request.Description);

        if (await planRepository.ExistsByNameAsync(plan.Name, ct))
        {
            throw new ConflictException($"Loại gói tập '{plan.Name}' đã tồn tại.");
        }

        await planRepository.AddAsync(plan, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return MembershipPlanDto.FromEntity(plan);
    }

    public async Task<MembershipDto> PurchaseAsync(
        Guid memberId,
        PurchaseMembershipRequest request,
        CancellationToken ct = default)
    {
        if (request.PlanId == Guid.Empty)
        {
            throw new DomainException("Vui lòng chọn loại gói tập hợp lệ.");
        }

        var member = await memberRepository.GetByIdAsync(memberId, ct)
            ?? throw new UnauthorizedDomainException("Không tìm thấy thông tin hội viên.");

        var plan = await planRepository.GetByIdAsync(request.PlanId, ct)
            ?? throw new NotFoundDomainException("Không tìm thấy loại gói tập đã chọn.");

        var pricingStrategy = PricingStrategyResolver.Resolve(request.PromoCode);
        var now = _clock.GetUtcNow();
        var today = ToVietnamDate(now);

        var existingRecords = await membershipRepository.GetByMemberIdAsync(memberId, ct) ?? [];

        if (existingRecords.Any(r => r.Membership.Status == MembershipStatus.PendingPayment))
        {
            throw new ConflictException(
                "Bạn đang có một đơn đăng ký gói tập chờ thanh toán. Vui lòng hoàn tất thanh toán tại quầy trước khi đăng ký thêm.");
        }

        var activeMembership = existingRecords
            .Select(r => r.Membership)
            .Where(m => m.Status == MembershipStatus.Active && m.EndDate >= today)
            .OrderByDescending(m => m.EndDate)
            .FirstOrDefault();

        var startDate = today;
        Guid? extendedIntoMembershipId = null;

        if (activeMembership is not null)
        {
            var alreadyExtended = existingRecords.Any(r =>
                r.Membership.Status == MembershipStatus.Extended &&
                r.Membership.ExtendedIntoMembershipId == activeMembership.Id);

            if (alreadyExtended)
            {
                throw new ConflictException(
                    $"Gói tập hiện tại của bạn (hết hạn {activeMembership.EndDate:dd/MM/yyyy}) đã được gia hạn cộng nối 1 lần. Vui lòng đợi gói hiện tại hết hạn để đăng ký gói mới.");
            }

            startDate = activeMembership.EndDate.AddDays(1);
            extendedIntoMembershipId = activeMembership.Id;
        }

        var membership = MembershipFactory.Create(
            member.Id,
            plan,
            startDate,
            pricingStrategy,
            now,
            extendedIntoMembershipId);

        await membershipRepository.AddAsync(membership, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return MembershipDto.FromDetails(new MembershipWithDetails(membership, plan, member), today);
    }

    public async Task<IReadOnlyList<MembershipDto>> GetMemberMembershipsAsync(
        Guid memberId,
        CancellationToken ct = default)
    {
        var today = ToVietnamDate(_clock.GetUtcNow());
        var records = await membershipRepository.GetByMemberIdAsync(memberId, ct);
        return records.Select(r => MembershipDto.FromDetails(r, today)).ToList();
    }

    public async Task<IReadOnlyList<MembershipDto>> GetAdminMembershipsAsync(
        string? statusFilter = null,
        CancellationToken ct = default)
    {
        MembershipStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(statusFilter))
        {
            if (!Enum.TryParse<MembershipStatus>(statusFilter.Trim(), ignoreCase: true, out var status))
            {
                throw new DomainException($"Bộ lọc trạng thái gói '{statusFilter}' không hợp lệ.");
            }

            parsedStatus = status;
        }

        var today = ToVietnamDate(_clock.GetUtcNow());
        var records = await membershipRepository.GetAllWithDetailsAsync(parsedStatus, ct);
        return records.Select(r => MembershipDto.FromDetails(r, today)).ToList();
    }

    public async Task<MembershipDto> ConfirmPaymentAsync(
        Guid membershipId,
        CancellationToken ct = default)
    {
        if (membershipId == Guid.Empty)
        {
            throw new DomainException("Mã hợp đồng gói tập không hợp lệ.");
        }

        var details = await membershipRepository.GetWithDetailsByIdAsync(membershipId, ct)
            ?? throw new NotFoundDomainException("Không tìm thấy hợp đồng gói tập cần xác nhận.");

        if (details.Membership.Status != MembershipStatus.PendingPayment)
        {
            throw new DomainException("Chỉ có thể kích hoạt gói đang ở trạng thái chờ thanh toán.");
        }

        var today = ToVietnamDate(_clock.GetUtcNow());
        var memberMemberships = await membershipRepository.GetTrackedByMemberIdAsync(details.Membership.MemberId, ct) ?? [];

        var targetActive = memberMemberships
            .Where(m => m.Id != details.Membership.Id && m.Status == MembershipStatus.Active && m.EndDate >= today)
            .OrderByDescending(m => m.Id == details.Membership.ExtendedIntoMembershipId)
            .ThenByDescending(m => m.EndDate)
            .FirstOrDefault();

        if (targetActive is not null)
        {
            var alreadyExtended = memberMemberships.Any(m =>
                m.Status == MembershipStatus.Extended &&
                m.ExtendedIntoMembershipId == targetActive.Id);

            if (alreadyExtended)
            {
                throw new ConflictException(
                    $"Gói tập đang hiệu lực của hội viên (hết hạn {targetActive.EndDate:dd/MM/yyyy}) đã được gia hạn cộng nối 1 lần và không thể cộng nối thêm.");
            }

            var extensionStart = targetActive.ExtendBy(details.Plan.DurationDays);
            details.Membership.MarkAsExtendedInto(targetActive.Id, extensionStart, details.Plan.DurationDays);
        }
        else
        {
            details.Membership.Activate(today, details.Plan.DurationDays);
        }

        await unitOfWork.SaveChangesAsync(ct);

        return MembershipDto.FromDetails(details, today);
    }

    private static DateOnly ToVietnamDate(DateTimeOffset timestamp) =>
        DateOnly.FromDateTime(timestamp.ToOffset(VietnamOffset).DateTime);
}
