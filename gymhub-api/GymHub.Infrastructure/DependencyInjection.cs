using GymHub.Application.Interfaces;
using GymHub.Application.Services;
using GymHub.Infrastructure.Messaging;
using GymHub.Infrastructure.Persistence;
using GymHub.Infrastructure.Persistence.Repositories;
using GymHub.Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GymHub.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? Environment.GetEnvironmentVariable("GYMHUB_DB")
            ?? throw new InvalidOperationException("Chưa cấu hình chuỗi kết nối ConnectionStrings:Default.");

        services.AddDbContext<GymHubDbContext>(options =>
            GymHubDbContextConfiguration.ConfigureNpgsql(options, connectionString));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<GymHubDbContext>());
        services.AddScoped<IMemberRepository, MemberRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IClassTypeRepository, ClassTypeRepository>();
        services.AddScoped<ITrainerRepository, TrainerRepository>();
        services.AddScoped<IClassSessionRepository, ClassSessionRepository>();
        services.AddScoped<IWaitlistRepository, WaitlistRepository>();
        services.AddScoped<IAdminReportRepository, AdminReportRepository>();

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<KafkaOptions>(configuration.GetSection(KafkaOptions.SectionName));
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, Argon2PasswordHasher>();
        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();

        // Kafka + Email Worker (Mốc 3 · Người B)
        services.AddSingleton<InMemoryNotificationChannel>();
        services.AddSingleton<INotificationLogStore, NotificationLogStore>();
        services.AddSingleton<IBookingEventPublisher, KafkaBookingEventPublisher>();
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddSingleton<BookingNotificationProcessor>();
        services.AddHostedService<BookingNotificationWorker>();

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ICatalogService, CatalogService>();
        services.AddScoped<IWaitlistService, WaitlistService>();
        services.AddScoped<IAdminReportService, AdminReportService>();

        return services;
    }
}
