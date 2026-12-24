using System.Text.Json;
using Confluent.Kafka;
using GymHub.Application.DTOs.Waitlist;
using GymHub.Application.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GymHub.Infrastructure.Messaging;

public sealed class BookingNotificationProcessor(
    IEmailSender emailSender,
    INotificationLogStore logStore,
    TimeProvider clock,
    ILogger<BookingNotificationProcessor> logger)
{
    public async Task<bool> ProcessAsync(BookingNotificationEvent evt, CancellationToken ct = default)
    {
        // Idempotency theo EventId: đảm bảo mỗi lần nhường chỗ chỉ gửi đúng 1 email duy nhất.
        if (!logStore.TryMarkProcessed(evt.EventId))
        {
            logger.LogWarning(
                "Bỏ qua sự kiện trùng lặp EventId={EventId} (EventType={EventType}, BookingId={BookingId}).",
                evt.EventId,
                evt.EventType,
                evt.BookingId);
            return false;
        }

        var startLocal = evt.StartsAt.ToOffset(TimeSpan.FromHours(7));
        var endLocal = evt.EndsAt.ToOffset(TimeSpan.FromHours(7));

        var subject = evt.EventType == "WaitlistPromoted"
            ? $"[GymHub] Bạn đã có chỗ lớp {evt.ClassTypeName} ({startLocal:dd/MM HH:mm})"
            : $"[GymHub] Xác nhận đặt chỗ lớp {evt.ClassTypeName} ({startLocal:dd/MM HH:mm})";

        var body =
            $"Xin chào {evt.MemberName},\n\n" +
            (evt.EventType == "WaitlistPromoted"
                ? $"Tin vui! Buổi tập {evt.ClassTypeName} vừa có chỗ trống và bạn đã được tự động đôn từ hàng chờ sang trạng thái Đã đặt (Booked).\n"
                : $"Lượt đặt lớp {evt.ClassTypeName} của bạn đã được xác nhận thành công.\n") +
            $"- Thời gian: {startLocal:dd/MM/yyyy HH:mm} – {endLocal:HH:mm}\n" +
            $"- Phòng tập: {evt.Room}\n" +
            $"- Mã lượt đặt: {evt.BookingId}\n\n" +
            "Vui lòng có mặt trước giờ học trong khung ±15 phút để quét mã QR check-in tại quầy.\n" +
            "Trân trọng,\nĐội ngũ GymHub.";

        var sendResult = await emailSender.SendAsync(
            new EmailMessage(evt.MemberEmail, evt.MemberName, subject, body),
            ct);

        logStore.AddLog(new NotificationLogDto(
            evt.EventId,
            evt.EventType,
            evt.MemberEmail,
            evt.MemberName,
            subject,
            body.Length > 180 ? body[..180] + "..." : body,
            sendResult.Transport,
            sendResult.Sent,
            clock.GetUtcNow()));

        return true;
    }
}

public sealed class BookingNotificationWorker(
    IOptions<KafkaOptions> kafkaOptions,
    InMemoryNotificationChannel inMemoryChannel,
    BookingNotificationProcessor processor,
    ILogger<BookingNotificationWorker> logger) : BackgroundService
{
    private readonly KafkaOptions _kafka = kafkaOptions.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var tasks = new List<Task>
        {
            ConsumeInMemoryAsync(stoppingToken)
        };

        if (_kafka.Enabled)
        {
            tasks.Add(Task.Run(() => ConsumeKafkaLoopAsync(stoppingToken), stoppingToken));
        }

        await Task.WhenAll(tasks);
    }

    private async Task ConsumeInMemoryAsync(CancellationToken ct)
    {
        await foreach (var evt in inMemoryChannel.Reader.ReadAllAsync(ct))
        {
            try
            {
                await processor.ProcessAsync(evt, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Lỗi xử lý InMemory notification EventId={EventId}", evt.EventId);
            }
        }
    }

    private async Task ConsumeKafkaLoopAsync(CancellationToken ct)
    {
        var config = new ConsumerConfig
        {
            BootstrapServers = _kafka.BootstrapServers,
            GroupId = _kafka.ConsumerGroupId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = true
        };

        using var consumer = new ConsumerBuilder<string, string>(config).Build();
        consumer.Subscribe(_kafka.BookingEventsTopic);
        logger.LogInformation(
            "BookingNotificationWorker đang lắng nghe Kafka topic {Topic} tại {Servers} (group: {Group})",
            _kafka.BookingEventsTopic,
            _kafka.BootstrapServers,
            _kafka.ConsumerGroupId);

        while (!ct.IsCancellationRequested)
        {
            try
            {
                var cr = consumer.Consume(TimeSpan.FromMilliseconds(500));
                if (cr?.Message?.Value is null)
                {
                    continue;
                }

                var evt = JsonSerializer.Deserialize<BookingNotificationEvent>(cr.Message.Value);
                if (evt is not null)
                {
                    await processor.ProcessAsync(evt, ct);
                }
            }
            catch (ConsumeException ex)
            {
                logger.LogWarning("Kafka ConsumeException: {Reason}", ex.Error.Reason);
                await Task.Delay(TimeSpan.FromSeconds(3), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Lỗi không xác định trong Kafka BookingNotificationWorker.");
                await Task.Delay(TimeSpan.FromSeconds(2), ct);
            }
        }

        consumer.Close();
    }
}
