using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using GymHub.Domain.Enums;
using GymHub.Domain.Exceptions;

namespace GymHub.Domain.Entities;

[Table("membership_plans")]
public sealed class MembershipPlan
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("name"), MaxLength(100)]
    public required string Name { get; set; }

    [Column("duration_days")]
    public int DurationDays { get; set; }

    [Column("price", TypeName = "numeric(12,0)")]
    public decimal Price { get; set; }

    [Column("description")]
    public string? Description { get; set; }
}

[Table("memberships")]
public sealed class Membership
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("member_id")]
    public Guid MemberId { get; set; }

    [Column("plan_id")]
    public Guid PlanId { get; set; }

    [Column("start_date")]
    public DateOnly StartDate { get; set; }

    [Column("end_date")]
    public DateOnly EndDate { get; set; }

    [Column("final_price", TypeName = "numeric(12,0)")]
    public decimal FinalPrice { get; set; }

    [Column("status")]
    public MembershipStatus Status { get; set; } = MembershipStatus.PendingPayment;

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; }

    [Column("extended_into_membership_id")]
    public Guid? ExtendedIntoMembershipId { get; set; }

    public void Activate(DateOnly startDate, int durationDays)
    {
        if (Status != MembershipStatus.PendingPayment)
        {
            throw new DomainException("Chỉ có thể kích hoạt gói đang ở trạng thái chờ thanh toán.");
        }

        if (durationDays <= 0)
        {
            throw new DomainException("Thời hạn gói phải lớn hơn 0 ngày.");
        }

        Status = MembershipStatus.Active;
        StartDate = startDate;
        EndDate = startDate.AddDays(durationDays - 1);
        ExtendedIntoMembershipId = null;
    }

    public DateOnly ExtendBy(int additionalDays)
    {
        if (Status != MembershipStatus.Active)
        {
            throw new DomainException("Chỉ có thể gia hạn cộng nối cho gói đang hiệu lực.");
        }

        if (additionalDays <= 0)
        {
            throw new DomainException("Thời hạn cộng nối phải lớn hơn 0 ngày.");
        }

        var extensionStart = EndDate.AddDays(1);
        EndDate = EndDate.AddDays(additionalDays);
        return extensionStart;
    }

    public void MarkAsExtendedInto(Guid targetMembershipId, DateOnly extensionStart, int durationDays)
    {
        if (Status != MembershipStatus.PendingPayment)
        {
            throw new DomainException("Chỉ có thể xác nhận cộng nối cho đơn đang chờ thanh toán.");
        }

        if (targetMembershipId == Guid.Empty || targetMembershipId == Id)
        {
            throw new DomainException("Hợp đồng gói tập nhận gia hạn không hợp lệ.");
        }

        if (durationDays <= 0)
        {
            throw new DomainException("Thời hạn gói phải lớn hơn 0 ngày.");
        }

        Status = MembershipStatus.Extended;
        ExtendedIntoMembershipId = targetMembershipId;
        StartDate = extensionStart;
        EndDate = extensionStart.AddDays(durationDays - 1);
    }

    public bool IsValidOn(DateOnly sessionDate) =>
        Status == MembershipStatus.Active && sessionDate >= StartDate && sessionDate <= EndDate;

    public MembershipStatus GetEffectiveStatus(DateOnly onDate) =>
        Status == MembershipStatus.Active && onDate > EndDate
            ? MembershipStatus.Expired
            : Status;
}

[Table("trainers")]
public sealed class Trainer
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("member_id")]
    public Guid MemberId { get; set; }

    [Column("full_name"), MaxLength(120)]
    public required string FullName { get; set; }

    [Column("slug"), MaxLength(120)]
    public required string Slug { get; set; }

    [Column("specialty"), MaxLength(150)]
    public string? Specialty { get; set; }

    [Column("bio")]
    public string? Bio { get; set; }
}

[Table("class_types")]
public sealed class ClassType
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("name"), MaxLength(100)]
    public required string Name { get; set; }

    [Column("slug"), MaxLength(100)]
    public required string Slug { get; set; }

    [Column("description")]
    public string? Description { get; set; }
}

[Table("class_sessions")]
public sealed class ClassSession
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("class_type_id")]
    public Guid ClassTypeId { get; set; }

    [Column("trainer_id")]
    public Guid TrainerId { get; set; }

    [Column("room_name"), MaxLength(80)]
    public required string RoomName { get; set; }

    [Column("starts_at")]
    public DateTimeOffset StartsAt { get; set; }

    [Column("ends_at")]
    public DateTimeOffset EndsAt { get; set; }

    [Column("completed_at")]
    public DateTimeOffset? CompletedAt { get; set; }

    [Column("capacity")]
    public int Capacity { get; set; }
}

[Table("bookings")]
public sealed class Booking
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("session_id")]
    public Guid SessionId { get; set; }

    [Column("member_id")]
    public Guid MemberId { get; set; }

    [Column("status")]
    public BookingStatus Status { get; set; } = BookingStatus.Booked;

    [Column("booked_at")]
    public DateTimeOffset BookedAt { get; set; }

    [Column("updated_at")]
    public DateTimeOffset UpdatedAt { get; set; }
}

[Table("check_ins")]
public sealed class CheckIn
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("member_id")]
    public Guid MemberId { get; set; }

    [Column("booking_id")]
    public Guid? BookingId { get; set; }

    [Column("checked_in_at")]
    public DateTimeOffset CheckedInAt { get; set; }

    [Column("qr_token"), MaxLength(120)]
    public required string QrToken { get; set; }
}
