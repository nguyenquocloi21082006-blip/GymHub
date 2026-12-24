using System.Text.Json;
using Confluent.Kafka;
using GymHub.Application.DTOs.Waitlist;
using GymHub.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GymHub.Infrastructure.Messaging;

public sealed class KafkaBookingEventPublisher : IBookingEventPublisher, IDisposable
{
    private readonly KafkaOptions _options;
    private readonly InMemoryNotificationChannel _inMemoryChannel;
    private readonly ILogger<KafkaBookingEventPublisher> _logger;
    private readonly IProducer<string, string>? _producer;

    public KafkaBookingEventPublisher(
        IOptions<KafkaOptions> options,
        InMemoryNotificationChannel inMemoryChannel,
        ILogger<KafkaBookingEventPublisher> logger)
    {
        _options = options.Value;
        _inMemoryChannel = inMemoryChannel;
        _logger = logger;

        if (_options.Enabled)
        {
            var config = new ProducerConfig
            {
                BootstrapServers = _options.BootstrapServers,
                Acks = Acks.All,
                EnableIdempotence = true,
                MessageTimeoutMs = 5000
            };
            _producer = new ProducerBuilder<string, string>(config).Build();
        }
    }

    public async Task PublishAsync(BookingNotificationEvent notificationEvent, CancellationToken ct = default)
    {
        if (_options.Enabled && _producer is not null)
        {
            var payload = JsonSerializer.Serialize(notificationEvent);
            var message = new Message<string, string>
            {
                Key = notificationEvent.SessionId.ToString(),
                Value = payload
            };

            try
            {
                var delivery = await _producer.ProduceAsync(_options.BookingEventsTopic, message, ct);
                _logger.LogInformation(
                    "Đã đẩy sự kiện {EventType} (EventId={EventId}) lên Kafka topic {Topic} [Partition {Partition}, Offset {Offset}]",
                    notificationEvent.EventType,
                    notificationEvent.EventId,
                    _options.BookingEventsTopic,
                    delivery.Partition.Value,
                    delivery.Offset.Value);
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Không kết nối được Kafka ({Servers}); chuyển sang InMemory Channel để không mất thông báo EventId={EventId}.",
                    _options.BootstrapServers,
                    notificationEvent.EventId);
            }
        }

        await _inMemoryChannel.Writer.WriteAsync(notificationEvent, ct);
        _logger.LogInformation(
            "Đã đưa sự kiện {EventType} (EventId={EventId}) vào InMemory Queue cho Email Worker.",
            notificationEvent.EventType,
            notificationEvent.EventId);
    }

    public void Dispose()
    {
        _producer?.Flush(TimeSpan.FromSeconds(2));
        _producer?.Dispose();
    }
}
