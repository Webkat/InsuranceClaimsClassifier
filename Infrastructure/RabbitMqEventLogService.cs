using System.Text;
using System.Text.Json;
using InsuranceClaimsClassifier.Models;
using RabbitMQ.Client;

namespace InsuranceClaimsClassifier.Infrastructure;

public interface IEventLogService
{
    Task PublishClassificationEventAsync(ClaimClassificationResult result, CancellationToken ct = default);
}

/// <summary>
/// Publishes classification events to RabbitMQ as business events.
/// Mirrors the event logging pattern used at Alka for BI and audit purposes.
/// Falls back gracefully if RabbitMQ is unavailable (e.g. local dev without broker).
/// </summary>
public class RabbitMqEventLogService : IEventLogService, IDisposable
{
    private readonly ILogger<RabbitMqEventLogService> _logger;
    private readonly RabbitMqOptions _options;
    private IConnection? _connection;
    private IModel? _channel;
    private bool _isAvailable;

    public RabbitMqEventLogService(IConfiguration config, ILogger<RabbitMqEventLogService> logger)
    {
        _logger = logger;
        _options = config.GetSection("RabbitMq").Get<RabbitMqOptions>() ?? new RabbitMqOptions();

        TryConnect();
    }

    private void TryConnect()
    {
        try
        {
            var factory = new ConnectionFactory
            {
                HostName = _options.HostName,
                Port = _options.Port,
                UserName = _options.UserName,
                Password = _options.Password,
                RequestedConnectionTimeout = TimeSpan.FromSeconds(3)
            };

            _connection = factory.CreateConnection("InsuranceClaimsClassifier");
            _channel = _connection.CreateModel();

            _channel.ExchangeDeclare(
                exchange: _options.ExchangeName,
                type: ExchangeType.Topic,
                durable: true,
                autoDelete: false);

            _channel.QueueDeclare(
                queue: _options.QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false);

            _channel.QueueBind(
                queue: _options.QueueName,
                exchange: _options.ExchangeName,
                routingKey: "claims.#");

            _isAvailable = true;
            _logger.LogInformation("RabbitMQ connected. Exchange: {Exchange}", _options.ExchangeName);
        }
        catch (Exception ex)
        {
            _isAvailable = false;
            _logger.LogWarning("RabbitMQ not available — events will be logged locally only. {Message}", ex.Message);
        }
    }

    public Task PublishClassificationEventAsync(ClaimClassificationResult result, CancellationToken ct = default)
    {
        var eventPayload = new
        {
            EventType = "claim.classified",
            result.ClassificationId,
            result.ClassifiedAt,
            result.ClaimType,
            result.Complexity,
            FraudFlagged = result.FraudAssessment.IsFlagged,
            FraudRiskLevel = result.FraudAssessment.RiskLevel.ToString(),
            result.ConfidenceScore
        };

        var json = JsonSerializer.Serialize(eventPayload);

        if (_isAvailable && _channel is { IsOpen: true })
        {
            try
            {
                var body = Encoding.UTF8.GetBytes(json);
                var props = _channel.CreateBasicProperties();
                props.Persistent = true;
                props.ContentType = "application/json";
                props.MessageId = result.ClassificationId.ToString();
                props.Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds());

                var routingKey = result.FraudAssessment.IsFlagged
                    ? "claims.classified.fraud-flagged"
                    : "claims.classified";

                _channel.BasicPublish(
                    exchange: _options.ExchangeName,
                    routingKey: routingKey,
                    basicProperties: props,
                    body: body);

                _logger.LogInformation(
                    "Event published to RabbitMQ. ClassificationId: {Id}, RoutingKey: {Key}",
                    result.ClassificationId, routingKey);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to publish event to RabbitMQ. Falling back to local log.");
                _logger.LogInformation("EVENT_FALLBACK: {Json}", json);
            }
        }
        else
        {
            // Graceful fallback: log to application log for dev/test environments
            _logger.LogInformation("EVENT_LOCAL: {Json}", json);
        }

        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _channel?.Close();
        _connection?.Close();
    }
}

public class RabbitMqOptions
{
    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string ExchangeName { get; set; } = "insurance.events";
    public string QueueName { get; set; } = "claims.classified";
}
