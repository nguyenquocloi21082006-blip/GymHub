using GymHub.Application.DTOs.Waitlist;
using GymHub.Application.Interfaces;
using GymHub.Application.Services;
using GymHub.Domain.Entities;
using GymHub.Domain.Enums;
using GymHub.Domain.Exceptions;
using Moq;

namespace GymHub.Tests.Waitlist;

public sealed class WaitlistServiceTests
{
    private readonly Mock<IWaitlistRepository> _waitlistRepo = new();
    private readonly Mock<IClassTypeRepository> _classTypes = new();
    private readonly Mock<ITrainerRepository> _trainers = new();
    private readonly Mock<IMemberRepository> _members = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IBookingEventPublisher> _publisher = new();
    private readonly FixedTimeProvider _clock = new(new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero));

    private WaitlistService CreateService()
    {
        _waitlistRepo
            .Setup(r => r.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<WaitlistActionResultDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<WaitlistActionResultDto>> fn, CancellationToken ct) => fn(ct));

        _waitlistRepo
            .Setup(r => r.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<WaitlistPromotionResultDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<WaitlistPromotionResultDto>> fn, CancellationToken ct) => fn(ct));

        return new WaitlistService(
            _waitlistRepo.Object,
            _classTypes.Object,
            _trainers.Object,
            _members.Object,
            _uow.Object,
            _publisher.Object,
            _clock);
    }

    private ClassSession CreateFutureSession(int capacity = 2) => new()
    {
        Id = Guid.NewGuid(),
        ClassTypeId = Guid.NewGuid(),
        TrainerId = Guid.NewGuid(),
        RoomName = "Studio A",
        StartsAt = _clock.GetUtcNow().AddHours(5),
        EndsAt = _clock.GetUtcNow().AddHours(6),
        Capacity = capacity
    };

    private static Member CreateMember(string name, string email, DateTimeOffset? lockedUntil = null) => new()
    {
        Id = Guid.NewGuid(),
        FullName = name,
        Email = email,
        PasswordHash = "hash",
        Role = UserRole.Member,
        BookingLockedUntil = lockedUntil
    };

    [Fact]
    public async Task JoinWaitlist_WhenSessionFullAndEligible_ReturnsWaitlistedPosition()
    {
        var session = CreateFutureSession(capacity: 1);
        var member = CreateMember("Nguyễn Văn An", "an@gymhub.vn");
        var queue = new List<Booking>();

        _waitlistRepo.Setup(r => r.GetSessionForUpdateAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(session);
        _members.Setup(m => m.GetByIdAsync(member.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(member);
        _waitlistRepo.Setup(r => r.HasActiveMembershipOnAsync(member.Id, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _waitlistRepo.Setup(r => r.HasOverlappingActiveBookingAsync(member.Id, session.StartsAt, session.EndsAt, session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _waitlistRepo.Setup(r => r.GetBookingBySessionAndMemberAsync(session.Id, member.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Booking?)null);
        _waitlistRepo.Setup(r => r.CountActiveBookingsAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        _waitlistRepo.Setup(r => r.AddBookingAsync(It.IsAny<Booking>(), It.IsAny<CancellationToken>()))
            .Callback<Booking, CancellationToken>((b, _) => queue.Add(b))
            .Returns(Task.CompletedTask);
        _waitlistRepo.Setup(r => r.GetWaitlistQueueAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => queue);

        var service = CreateService();
        var result = await service.JoinWaitlistAsync(session.Id, member.Id);

        Assert.Equal("Waitlisted", result.Status);
        Assert.Equal(1, result.Position);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task JoinWaitlist_WhenMemberLocked_ThrowsForbidden_QT5()
    {
        var session = CreateFutureSession(capacity: 1);
        var member = CreateMember("Bị Khoá", "lock@gymhub.vn", lockedUntil: _clock.GetUtcNow().AddDays(3));

        _waitlistRepo.Setup(r => r.GetSessionForUpdateAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(session);
        _members.Setup(m => m.GetByIdAsync(member.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(member);

        var service = CreateService();
        await Assert.ThrowsAsync<ForbiddenDomainException>(() => service.JoinWaitlistAsync(session.Id, member.Id));
    }

    [Fact]
    public async Task JoinWaitlist_WhenMembershipExpired_ThrowsForbidden_QT1()
    {
        var session = CreateFutureSession(capacity: 1);
        var member = CreateMember("Hết Gói", "expired@gymhub.vn");

        _waitlistRepo.Setup(r => r.GetSessionForUpdateAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(session);
        _members.Setup(m => m.GetByIdAsync(member.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(member);
        _waitlistRepo.Setup(r => r.HasActiveMembershipOnAsync(member.Id, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var service = CreateService();
        await Assert.ThrowsAsync<ForbiddenDomainException>(() => service.JoinWaitlistAsync(session.Id, member.Id));
    }

    [Fact]
    public async Task JoinWaitlist_WhenOverlappingSession_ThrowsConflict_QT3()
    {
        var session = CreateFutureSession(capacity: 1);
        var member = CreateMember("Trùng Giờ", "overlap@gymhub.vn");

        _waitlistRepo.Setup(r => r.GetSessionForUpdateAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(session);
        _members.Setup(m => m.GetByIdAsync(member.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(member);
        _waitlistRepo.Setup(r => r.HasActiveMembershipOnAsync(member.Id, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _waitlistRepo.Setup(r => r.HasOverlappingActiveBookingAsync(member.Id, session.StartsAt, session.EndsAt, session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = CreateService();
        await Assert.ThrowsAsync<ConflictException>(() => service.JoinWaitlistAsync(session.Id, member.Id));
    }

    [Fact]
    public async Task JoinWaitlist_WhenSessionHasOpenSpots_ThrowsDomainException()
    {
        var session = CreateFutureSession(capacity: 10);
        var member = CreateMember("Còn Chỗ", "open@gymhub.vn");

        _waitlistRepo.Setup(r => r.GetSessionForUpdateAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(session);
        _members.Setup(m => m.GetByIdAsync(member.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(member);
        _waitlistRepo.Setup(r => r.HasActiveMembershipOnAsync(member.Id, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _waitlistRepo.Setup(r => r.HasOverlappingActiveBookingAsync(member.Id, session.StartsAt, session.EndsAt, session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _waitlistRepo.Setup(r => r.GetBookingBySessionAndMemberAsync(session.Id, member.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Booking?)null);
        _waitlistRepo.Setup(r => r.CountActiveBookingsAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(5);

        var service = CreateService();
        await Assert.ThrowsAsync<DomainException>(() => service.JoinWaitlistAsync(session.Id, member.Id));
    }

    [Fact]
    public async Task LeaveWaitlist_WhenWaitlisted_MarksCancelled()
    {
        var session = CreateFutureSession(capacity: 1);
        var memberId = Guid.NewGuid();
        var booking = new Booking
        {
            Id = Guid.NewGuid(),
            SessionId = session.Id,
            MemberId = memberId,
            Status = BookingStatus.Waitlisted,
            BookedAt = _clock.GetUtcNow().AddMinutes(-10),
            UpdatedAt = _clock.GetUtcNow().AddMinutes(-10)
        };

        _waitlistRepo.Setup(r => r.GetBookingBySessionAndMemberAsync(session.Id, memberId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(booking);

        var service = CreateService();
        var result = await service.LeaveWaitlistAsync(session.Id, memberId);

        Assert.Equal("Cancelled", result.Status);
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PromoteNextFromWaitlist_SkipsExpiredFirstCandidate_PromotesSecondAndPublishesEvent()
    {
        var session = CreateFutureSession(capacity: 2);
        var expiredMember = CreateMember("Người 1 Hết Gói", "m1@gymhub.vn");
        var eligibleMember = CreateMember("Người 2 Hợp Lệ", "m2@gymhub.vn");

        var b1 = new Booking
        {
            Id = Guid.NewGuid(),
            SessionId = session.Id,
            MemberId = expiredMember.Id,
            Status = BookingStatus.Waitlisted,
            BookedAt = _clock.GetUtcNow().AddMinutes(-30),
            UpdatedAt = _clock.GetUtcNow().AddMinutes(-30)
        };
        var b2 = new Booking
        {
            Id = Guid.NewGuid(),
            SessionId = session.Id,
            MemberId = eligibleMember.Id,
            Status = BookingStatus.Waitlisted,
            BookedAt = _clock.GetUtcNow().AddMinutes(-20),
            UpdatedAt = _clock.GetUtcNow().AddMinutes(-20)
        };

        _waitlistRepo.Setup(r => r.GetSessionForUpdateAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(session);
        _waitlistRepo.Setup(r => r.CountActiveBookingsAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(1); // Còn 1 chỗ trống
        _waitlistRepo.Setup(r => r.GetWaitlistQueueAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([b1, b2]);
        _waitlistRepo.Setup(r => r.GetMembersByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, Member>
            {
                [expiredMember.Id] = expiredMember,
                [eligibleMember.Id] = eligibleMember
            });
        _waitlistRepo.Setup(r => r.HasActiveMembershipOnAsync(expiredMember.Id, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _waitlistRepo.Setup(r => r.HasActiveMembershipOnAsync(eligibleMember.Id, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _waitlistRepo.Setup(r => r.HasOverlappingActiveBookingAsync(eligibleMember.Id, session.StartsAt, session.EndsAt, session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _classTypes.Setup(c => c.GetByIdAsync(session.ClassTypeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ClassType { Id = session.ClassTypeId, Name = "Yoga cơ bản", Slug = "yoga-co-ban" });

        BookingNotificationEvent? publishedEvent = null;
        _publisher.Setup(p => p.PublishAsync(It.IsAny<BookingNotificationEvent>(), It.IsAny<CancellationToken>()))
            .Callback<BookingNotificationEvent, CancellationToken>((e, _) => publishedEvent = e)
            .Returns(Task.CompletedTask);

        var service = CreateService();
        var result = await service.PromoteNextFromWaitlistAsync(session.Id);

        Assert.True(result.Promoted);
        Assert.Equal(b2.Id, result.BookingId);
        Assert.Equal(eligibleMember.Id, result.MemberId);
        Assert.Equal(BookingStatus.Booked, b2.Status);
        Assert.Equal(BookingStatus.Waitlisted, b1.Status);
        Assert.Single(result.SkippedReasons);

        Assert.NotNull(publishedEvent);
        Assert.Equal("WaitlistPromoted", publishedEvent!.EventType);
        Assert.Equal(eligibleMember.Email, publishedEvent.MemberEmail);
        Assert.Equal(result.EventId, publishedEvent.EventId);
    }

    [Fact]
    public async Task PromoteNextFromWaitlist_WhenSessionFull_DoesNotPromoteOrPublish()
    {
        var session = CreateFutureSession(capacity: 2);
        _waitlistRepo.Setup(r => r.GetSessionForUpdateAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(session);
        _waitlistRepo.Setup(r => r.CountActiveBookingsAsync(session.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(2);

        var service = CreateService();
        var result = await service.PromoteNextFromWaitlistAsync(session.Id);

        Assert.False(result.Promoted);
        _publisher.Verify(p => p.PublishAsync(It.IsAny<BookingNotificationEvent>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private sealed class FixedTimeProvider(DateTimeOffset fixedUtc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => fixedUtc;
    }
}
