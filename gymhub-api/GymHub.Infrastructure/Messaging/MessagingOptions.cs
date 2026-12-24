namespace GymHub.Infrastructure.Messaging;

public sealed class KafkaOptions
{
    public const string SectionName = "Kafka";

    public bool Enabled { get; set; } = false;
    public string BootstrapServers { get; set; } = "localhost:9092";
    public string BookingEventsTopic { get; set; } = "booking-events";
    public string ConsumerGroupId { get; set; } = "gymhub-email-worker";
}

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public bool SmtpEnabled { get; set; } = false;
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1025;
    public bool EnableSsl { get; set; } = false;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string FromEmail { get; set; } = "no-reply@gymhub.vn";
    public string FromName { get; set; } = "GymHub Thông Báo";
}
