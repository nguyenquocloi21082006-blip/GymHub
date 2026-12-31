using GymHub.Application.Interfaces;
using GymHub.Domain.Entities;
using GymHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql.NameTranslation;

namespace GymHub.Infrastructure.Persistence;

public static class GymHubDbContextConfiguration
{
    private static readonly NpgsqlNullNameTranslator Labels = new();

    public static void ConfigureNpgsql(DbContextOptionsBuilder options, string connectionString)
    {
        options.UseNpgsql(connectionString, pg =>
        {
            pg.MapEnum<UserRole>("user_role", nameTranslator: Labels);
            pg.MapEnum<MembershipStatus>("membership_status", nameTranslator: Labels);
            pg.MapEnum<BookingStatus>("booking_status", nameTranslator: Labels);
        });
    }
}

public sealed class GymHubDbContext(DbContextOptions<GymHubDbContext> options)
    : DbContext(options), IUnitOfWork
{
    public DbSet<Member> Members => Set<Member>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<MembershipPlan> MembershipPlans => Set<MembershipPlan>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<Trainer> Trainers => Set<Trainer>();
    public DbSet<ClassType> ClassTypes => Set<ClassType>();
    public DbSet<ClassSession> ClassSessions => Set<ClassSession>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<CheckIn> CheckIns => Set<CheckIn>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Member>(b =>
        {
            b.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            b.HasIndex(x => x.Email).IsUnique();
            b.Property(x => x.Role).HasDefaultValue(UserRole.Member);
            b.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
        });

        model.Entity<RefreshToken>(b =>
        {
            b.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            b.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => x.TokenHash).IsUnique();
            b.HasIndex(x => new { x.MemberId, x.RevokedAt })
                .HasDatabaseName("idx_refresh_tokens_member_active");
            b.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
        });

        model.Entity<MembershipPlan>(b =>
        {
            b.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            b.HasIndex(x => x.Name).IsUnique();
            b.ToTable(t => t.HasCheckConstraint("ck_membership_plans_duration_days", "duration_days > 0"));
            b.ToTable(t => t.HasCheckConstraint("ck_membership_plans_price", "price >= 0"));
        });

        model.Entity<Membership>(b =>
        {
            b.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            b.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne<MembershipPlan>().WithMany().HasForeignKey(x => x.PlanId)
                .OnDelete(DeleteBehavior.Restrict);
            b.ToTable(t => t.HasCheckConstraint("ck_memberships_end_date", "end_date >= start_date"));
            b.ToTable(t => t.HasCheckConstraint("ck_memberships_final_price", "final_price >= 0"));
            b.Property(x => x.Status).HasDefaultValue(MembershipStatus.PendingPayment);
            b.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            b.HasOne<Membership>().WithMany().HasForeignKey(x => x.ExtendedIntoMembershipId)
                .OnDelete(DeleteBehavior.SetNull);
            b.HasIndex(x => x.ExtendedIntoMembershipId)
                .HasDatabaseName("idx_memberships_extended_into");
            b.HasIndex(x => new { x.MemberId, x.Status })
                .HasDatabaseName("idx_memberships_member_status");
        });

        model.Entity<Trainer>(b =>
        {
            b.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            b.HasIndex(x => x.MemberId).IsUnique();
            b.HasOne<Member>().WithOne().HasForeignKey<Trainer>(x => x.MemberId)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.Slug).IsUnique();
        });

        model.Entity<ClassType>(b =>
        {
            b.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            b.HasIndex(x => x.Name).IsUnique();
            b.HasIndex(x => x.Slug).IsUnique();
        });

        model.Entity<ClassSession>(b =>
        {
            b.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            b.HasOne<ClassType>().WithMany().HasForeignKey(x => x.ClassTypeId)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Trainer>().WithMany().HasForeignKey(x => x.TrainerId)
                .OnDelete(DeleteBehavior.Restrict);
            b.ToTable(t => t.HasCheckConstraint("ck_class_sessions_ends_at", "ends_at > starts_at"));
            b.ToTable(t => t.HasCheckConstraint("ck_class_sessions_capacity", "capacity > 0"));
            b.HasIndex(x => x.StartsAt).HasDatabaseName("idx_class_sessions_starts_at");
        });

        model.Entity<Booking>(b =>
        {
            b.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            b.HasOne<ClassSession>().WithMany().HasForeignKey(x => x.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
            b.Property(x => x.Status).HasDefaultValue(BookingStatus.Booked);
            b.Property(x => x.BookedAt).HasDefaultValueSql("now()");
            b.Property(x => x.UpdatedAt).HasDefaultValueSql("now()");
            b.HasIndex(x => new { x.SessionId, x.MemberId }).IsUnique()
                .HasFilter("status <> 'Cancelled'");
            b.HasIndex(x => new { x.SessionId, x.Status })
                .HasDatabaseName("idx_bookings_session_status");
            b.HasAlternateKey(x => new { x.Id, x.MemberId });
        });

        model.Entity<CheckIn>(b =>
        {
            b.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            b.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => x.BookingId).IsUnique();
            b.Property(x => x.CheckedInAt).HasDefaultValueSql("now()");
            b.HasOne<Booking>().WithMany()
                .HasForeignKey(x => new { x.BookingId, x.MemberId })
                .HasPrincipalKey(x => new { x.Id, x.MemberId })
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
