using System.Collections.Concurrent;
using System.Threading.Channels;
using GymHub.Application.DTOs.Waitlist;
using GymHub.Application.Interfaces;

namespace GymHub.Infrastructure.Messaging;

public sealed class InMemoryNotificationChannel
{
    private readonly Channel<BookingNotificationEvent> _channel =
        Channel.CreateUnbounded<BookingNotificationEvent>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });

    public ChannelWriter<BookingNotificationEvent> Writer => _channel.Writer;
    public ChannelReader<BookingNotificationEvent> Reader => _channel.Reader;
}

public sealed class NotificationLogStore : INotificationLogStore
{
    private readonly ConcurrentDictionary<Guid, byte> _processedEventIds = new();
    private readonly ConcurrentQueue<NotificationLogDto> _logs = new();
    private const int MaxStoredLogs = 200;

    public bool TryMarkProcessed(Guid eventId) =>
        _processedEventIds.TryAdd(eventId, 0);

    public void AddLog(NotificationLogDto log)
    {
        _logs.Enqueue(log);
        while (_logs.Count > MaxStoredLogs && _logs.TryDequeue(out _))
        {
        }
    }

    public IReadOnlyList<NotificationLogDto> GetRecent(int limit = 50) =>
        _logs.Reverse().Take(Math.Clamp(limit, 1, MaxStoredLogs)).ToList();
}
