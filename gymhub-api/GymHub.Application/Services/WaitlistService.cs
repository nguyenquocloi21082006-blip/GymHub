using GymHub.Application.DTOs.Waitlist;
using GymHub.Application.Interfaces;
using GymHub.Domain.Entities;
using GymHub.Domain.Enums;
using GymHub.Domain.Exceptions;

namespace GymHub.Application.Services;

public interface IWaitlistService
{
    Task<SessionWaitlistResponseDto> GetSessionWaitlistAsync(
        Guid sessionId,
        Guid? currentMemberId = null,
        bool includeMemberDetails = false,
        CancellationToken ct = default);

    Task<IReadOnlyList<MyWaitlistItemDto>> GetMyWaitlistAsync(
        Guid memberId,
        CancellationToken ct = default);

    Task<WaitlistActionResultDto> JoinWaitlistAsync(
        Guid sessionId,
        Guid memberId,
        CancellationToken ct = default);

    Task<WaitlistActionResultDto> LeaveWaitlistAsync(
        Guid sessionId,
        Guid memberId,
        CancellationToken ct = default);

    /// <summary>
    /// Đôn người hợp lệ đầu tiên trong hàng chờ (FIFO theo booked_at, id) lên trạng thái Booked
    /// khi buổi tập có chỗ trống, sau đó phát sự kiện Kafka để Worker gửi email thông báo.
    /// Người A chỉ cần gọi hàm này ngay sau khi huỷ booking thành công (QT4).
    /// </summary>
    Task<WaitlistPromotionResultDto> PromoteNextFromWaitlistAsync(
        Guid sessionId,
        CancellationToken ct = default);
}

public sealed class WaitlistService(
    IWaitlistRepository waitlistRepository,
    IClassTypeRepository classTypes,
    ITrainerRepository trainers,
    IMemberRepository members,
    IUnitOfWork unitOfWork,
    IBookingEventPublisher eventPublisher,
    TimeProvider clock) : IWaitlistService
{
    public async Task<SessionWaitlistResponseDto> GetSessionWaitlistAsync(
        Guid sessionId,
        Guid? currentMemberId = null,
        bool includeMemberDetails = false,
        CancellationToken ct = default)
    {
        var session = await waitlistRepository.GetSessionForUpdateAsync(sessionId, ct)
            ?? throw new NotFoundDomainException("Không tìm thấy buổi tập.");

        var classType = await classTypes.GetByIdAsync(session.ClassTypeId, ct);
        var bookedCount = await waitlistRepository.CountActiveBookingsAsync(sessionId, ct);
        var queue = await waitlistRepository.GetWaitlistQueueAsync(sessionId, ct);

        int? myPosition = null;
        Guid? myBookingId = null;

        var memberMap = includeMemberDetails && queue.Count > 0
            ? await waitlistRepository.GetMembersByIdsAsync(queue.Select(q => q.MemberId), ct)
            : new Dictionary<Guid, Member>();

        var entries = new List<WaitlistEntryDto>(includeMemberDetails ? queue.Count : 0);
        for (var i = 0; i < queue.Count; i++)
        {
            var booking = queue[i];
            var position = i + 1;

            if (currentMemberId.HasValue && booking.MemberId == currentMemberId.Value)
            {
                myPosition = position;
                myBookingId = booking.Id;
            }

            if (includeMemberDetails)
            {
                memberMap.TryGetValue(booking.MemberId, out var member);
                entries.Add(new WaitlistEntryDto(
                    booking.Id,
                    booking.SessionId,
                    booking.MemberId,
                    member?.FullName ?? "Hội viên",
                    member?.Email ?? string.Empty,
                    position,
                    booking.BookedAt,
                    booking.Status.ToString()));
            }
        }

        return new SessionWaitlistResponseDto(
            session.Id,
            classType?.Name ?? "Lớp học",
            session.Capacity,
            bookedCount,
            queue.Count,
            myPosition,
            myBookingId,
            entries);
    }

    public async Task<IReadOnlyList<MyWaitlistItemDto>> GetMyWaitlistAsync(
        Guid memberId,
        CancellationToken ct = default)
    {
        var myBookings = await waitlistRepository.GetWaitlistedBookingsByMemberAsync(memberId, ct);
        if (myBookings.Count == 0)
        {
            return [];
        }

        var allTypes = (await classTypes.GetAllAsync(ct)).ToDictionary(x => x.Id);
        var allTrainers = (await trainers.GetAllAsync(ct)).ToDictionary(x => x.Id);

        var result = new List<MyWaitlistItemDto>(myBookings.Count);
        foreach (var booking in myBookings)
        {
            var session = await waitlistRepository.GetSessionForUpdateAsync(booking.SessionId, ct);
            if (session is null)
            {
                continue;
            }

            var queue = await waitlistRepository.GetWaitlistQueueAsync(session.Id, ct);
            var index = -1;
            for (var i = 0; i < queue.Count; i++)
            {
                if (queue[i].Id == booking.Id)
                {
                    index = i;
                    break;
                }
            }

            allTypes.TryGetValue(session.ClassTypeId, out var classType);
            allTrainers.TryGetValue(session.TrainerId, out var trainer);

            result.Add(new MyWaitlistItemDto(
                booking.Id,
                session.Id,
                classType?.Name ?? "Lớp học",
                classType?.Slug ?? string.Empty,
                trainer?.FullName ?? "HLV",
                session.RoomName,
                session.StartsAt,
                session.EndsAt,
                index >= 0 ? index + 1 : 1,
                queue.Count,
                booking.BookedAt));
        }

        return result.OrderBy(x => x.StartsAt).ToList();
    }

    public async Task<WaitlistActionResultDto> JoinWaitlistAsync(
        Guid sessionId,
        Guid memberId,
        CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();

        return await waitlistRepository.ExecuteInTransactionAsync(async token =>
        {
            var session = await waitlistRepository.GetSessionForUpdateAsync(sessionId, token)
                ?? throw new NotFoundDomainException("Không tìm thấy buổi tập.");

            if (session.StartsAt <= now)
            {
                throw new DomainException("Buổi tập đã bắt đầu hoặc đã kết thúc, không thể vào hàng chờ.");
            }

            var member = await members.GetByIdAsync(memberId, token)
                ?? throw new UnauthorizedDomainException("Không tìm thấy tài khoản hội viên.");

            // QT5: Kiểm tra khoá đặt lớp 7 ngày do vắng 3 lần trong 30 ngày
            if (!member.CanBook(now))
            {
                throw new ForbiddenDomainException(
                    $"Tài khoản đang bị tạm khoá đặt lớp đến {member.BookingLockedUntil:dd/MM/yyyy HH:mm} (QT5).");
            }

            // QT1: Kiểm tra gói tập còn Active vào ngày diễn ra buổi tập
            var sessionDate = DateOnly.FromDateTime(session.StartsAt.UtcDateTime);
            var hasMembership = await waitlistRepository.HasActiveMembershipOnAsync(memberId, sessionDate, token);
            if (!hasMembership)
            {
                throw new ForbiddenDomainException(
                    "Bạn cần có gói tập đang hoạt động (Active) còn hạn vào ngày học để vào hàng chờ (QT1).");
            }

            // QT3: Kiểm tra không trùng lịch với buổi khác đã đặt
            var hasOverlap = await waitlistRepository.HasOverlappingActiveBookingAsync(
                memberId, session.StartsAt, session.EndsAt, sessionId, token);
            if (hasOverlap)
            {
                throw new ConflictException(
                    "Bạn đã có một buổi tập khác trùng khung giờ này (QT3).");
            }

            var existing = await waitlistRepository.GetBookingBySessionAndMemberAsync(sessionId, memberId, token);
            if (existing is not null)
            {
                if (existing.Status == BookingStatus.Booked || existing.Status == BookingStatus.CheckedIn)
                {
                    throw new ConflictException("Bạn đã đặt chỗ thành công buổi tập này rồi.");
                }

                if (existing.Status == BookingStatus.Waitlisted)
                {
                    throw new ConflictException("Bạn đang ở trong hàng chờ của buổi tập này rồi.");
                }
            }

            // QT2: Chỉ vào hàng chờ khi buổi tập đã đủ chỗ
            var activeBooked = await waitlistRepository.CountActiveBookingsAsync(sessionId, token);
            if (activeBooked < session.Capacity)
            {
                throw new DomainException(
                    $"Buổi tập hiện vẫn còn {session.Capacity - activeBooked} chỗ trống, bạn hãy đặt chỗ trực tiếp thay vì vào hàng chờ.");
            }

            Booking booking;
            if (existing is not null)
            {
                // Kích hoạt lại dòng booking cũ đã Cancelled và xếp cuối hàng chờ với thời điểm hiện tại
                existing.Status = BookingStatus.Waitlisted;
                existing.BookedAt = now;
                existing.UpdatedAt = now;
                booking = existing;
            }
            else
            {
                booking = new Booking
                {
                    Id = Guid.NewGuid(),
                    SessionId = sessionId,
                    MemberId = memberId,
                    Status = BookingStatus.Waitlisted,
                    BookedAt = now,
                    UpdatedAt = now
                };
                await waitlistRepository.AddBookingAsync(booking, token);
            }

            await unitOfWork.SaveChangesAsync(token);

            var queue = await waitlistRepository.GetWaitlistQueueAsync(sessionId, token);
            var position = queue.Count;
            for (var i = 0; i < queue.Count; i++)
            {
                if (queue[i].Id == booking.Id)
                {
                    position = i + 1;
                    break;
                }
            }

            return new WaitlistActionResultDto(
                booking.Id,
                sessionId,
                booking.Status.ToString(),
                position,
                $"Bạn đã vào hàng chờ ở vị trí #{position}. Hệ thống sẽ gửi email ngay khi có chỗ trống.");
        }, ct);
    }

    public async Task<WaitlistActionResultDto> LeaveWaitlistAsync(
        Guid sessionId,
        Guid memberId,
        CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();

        return await waitlistRepository.ExecuteInTransactionAsync(async token =>
        {
            var booking = await waitlistRepository.GetBookingBySessionAndMemberAsync(sessionId, memberId, token)
                ?? throw new NotFoundDomainException("Bạn không có trong hàng chờ của buổi tập này.");

            if (booking.MemberId != memberId)
            {
                throw new ForbiddenDomainException("Bạn không có quyền huỷ hàng chờ của hội viên khác.");
            }

            if (booking.Status != BookingStatus.Waitlisted)
            {
                throw new DomainException("Lượt đặt này không ở trạng thái hàng chờ.");
            }

            booking.Status = BookingStatus.Cancelled;
            booking.UpdatedAt = now;
            await unitOfWork.SaveChangesAsync(token);

            return new WaitlistActionResultDto(
                booking.Id,
                sessionId,
                booking.Status.ToString(),
                null,
                "Bạn đã rời khỏi hàng chờ thành công.");
        }, ct);
    }

    public async Task<WaitlistPromotionResultDto> PromoteNextFromWaitlistAsync(
        Guid sessionId,
        CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        BookingNotificationEvent? notificationToPublish = null;

        var result = await waitlistRepository.ExecuteInTransactionAsync(async token =>
        {
            var session = await waitlistRepository.GetSessionForUpdateAsync(sessionId, token)
                ?? throw new NotFoundDomainException("Không tìm thấy buổi tập.");

            if (session.StartsAt <= now)
            {
                return new WaitlistPromotionResultDto(
                    false, null, null, null, null, null,
                    "Buổi tập đã bắt đầu hoặc kết thúc nên không đôn hàng chờ.",
                    []);
            }

            var activeBooked = await waitlistRepository.CountActiveBookingsAsync(sessionId, token);
            if (activeBooked >= session.Capacity)
            {
                return new WaitlistPromotionResultDto(
                    false, null, null, null, null, null,
                    "Buổi tập hiện vẫn đủ sức chứa, chưa có chỗ trống để đôn hàng chờ.",
                    []);
            }

            var queue = await waitlistRepository.GetWaitlistQueueAsync(sessionId, token);
            if (queue.Count == 0)
            {
                return new WaitlistPromotionResultDto(
                    false, null, null, null, null, null,
                    "Không có hội viên nào trong hàng chờ của buổi tập này.",
                    []);
            }

            var memberMap = await waitlistRepository.GetMembersByIdsAsync(queue.Select(q => q.MemberId), token);
            var sessionDate = DateOnly.FromDateTime(session.StartsAt.UtcDateTime);
            var skippedReasons = new List<string>();

            foreach (var candidate in queue)
            {
                if (!memberMap.TryGetValue(candidate.MemberId, out var member))
                {
                    skippedReasons.Add($"Bỏ qua booking {candidate.Id}: không tìm thấy hồ sơ hội viên.");
                    continue;
                }

                // Kiểm tra lại QT5 (bị khoá 7 ngày sau khi vào hàng chờ)
                if (!member.CanBook(now))
                {
                    skippedReasons.Add($"Bỏ qua {member.FullName}: tài khoản đang bị khoá đặt lớp (QT5).");
                    continue;
                }

                // Kiểm tra lại QT1 (gói tập vừa hết hạn trước khi đến lượt)
                var hasValidMembership = await waitlistRepository.HasActiveMembershipOnAsync(
                    candidate.MemberId, sessionDate, token);
                if (!hasValidMembership)
                {
                    skippedReasons.Add($"Bỏ qua {member.FullName}: gói tập không còn hiệu lực vào ngày tập (QT1).");
                    continue;
                }

                // Kiểm tra lại QT3 (đã đặt buổi khác trùng giờ trong lúc chờ)
                var hasOverlap = await waitlistRepository.HasOverlappingActiveBookingAsync(
                    candidate.MemberId, session.StartsAt, session.EndsAt, sessionId, token);
                if (hasOverlap)
                {
                    skippedReasons.Add($"Bỏ qua {member.FullName}: đã có lịch tập khác trùng giờ (QT3).");
                    continue;
                }

                candidate.Status = BookingStatus.Booked;
                candidate.UpdatedAt = now;
                await unitOfWork.SaveChangesAsync(token);

                var classType = await classTypes.GetByIdAsync(session.ClassTypeId, token);
                var eventId = Guid.NewGuid();
                notificationToPublish = new BookingNotificationEvent(
                    EventId: eventId,
                    EventType: "WaitlistPromoted",
                    BookingId: candidate.Id,
                    SessionId: session.Id,
                    MemberId: member.Id,
                    MemberName: member.FullName,
                    MemberEmail: member.Email,
                    ClassTypeName: classType?.Name ?? "Lớp tập GymHub",
                    Room: session.RoomName,
                    StartsAt: session.StartsAt,
                    EndsAt: session.EndsAt,
                    OccurredAt: now);

                return new WaitlistPromotionResultDto(
                    true,
                    candidate.Id,
                    member.Id,
                    member.FullName,
                    member.Email,
                    eventId,
                    $"Đã đôn {member.FullName} từ hàng chờ lên Booked và đẩy sự kiện gửi email.",
                    skippedReasons);
            }

            return new WaitlistPromotionResultDto(
                false, null, null, null, null, null,
                "Không có ứng viên nào trong hàng chờ đủ điều kiện (QT1/QT3/QT5) để đôn chỗ.",
                skippedReasons);
        }, ct);

        // Phát sự kiện sau khi Transaction DB đã commit thành công để tránh phantom notification
        if (notificationToPublish is not null)
        {
            await eventPublisher.PublishAsync(notificationToPublish, ct);
        }

        return result;
    }
}
