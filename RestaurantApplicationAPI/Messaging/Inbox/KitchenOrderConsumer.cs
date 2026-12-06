
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RestaurantApplicationAPI.Configuration;
using RestaurantApplicationAPI.Messaging.Events;
using RestaurantApplicationAPI.Messaging.RabbitMQ;
using System.Text.Json;

namespace RestaurantApplicationAPI.Messaging.Inbox
{
    public class KitchenOrderConsumer : BackgroundService
    {
        private readonly RabbitMQConnection _connection;
        private readonly RabbitMQRetryPublisher _retryPublisher;
        private readonly RabbitMQTopology _topology;
        private readonly RabbitMQSettings _settings;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<KitchenOrderConsumer> _logger;

        public KitchenOrderConsumer(
            RabbitMQConnection connection,
            RabbitMQRetryPublisher retryPublisher,
            RabbitMQTopology topology,
            IOptions<RabbitMQSettings> options,
            IServiceScopeFactory scopeFactory,
            ILogger<KitchenOrderConsumer> logger)
        {
            _connection = connection;
            _retryPublisher = retryPublisher;
            _topology = topology;
            _settings = options.Value;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                await _topology.DeclareTopologyAsync(stoppingToken);

                var connection = await _connection.GetConnectionAsync(stoppingToken);

                await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

                await channel.BasicQosAsync(
                    prefetchSize: 0,
                    prefetchCount: 1,
                    global: false,
                    cancellationToken: stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);

                consumer.ReceivedAsync += async (_, eventArgs) =>
                {
                    await HandleMessageAsync(
                        channel,
                        eventArgs,
                        stoppingToken);
                };

                await channel.BasicConsumeAsync(
                    queue: _settings.QueueName,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                _logger.LogInformation("Kitchen Consumer listening on queue {QueueName}.", _settings.QueueName);

                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                _logger.LogInformation("Kitchen Order Consumer cancellation requested.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Kitchen Order Consumer encountered an error.");
                throw;
            }

            _logger.LogInformation("Kitchen Order Consumer stopped.");
        }

        private async Task HandleMessageAsync(IChannel channel, BasicDeliverEventArgs eventArgs, CancellationToken cancellationToken)
        {
            var body = eventArgs.Body.ToArray();

            var messageId = eventArgs.BasicProperties.MessageId ?? string.Empty;

            var messageType = eventArgs.BasicProperties.Type ?? string.Empty;

            var headers = eventArgs.BasicProperties.Headers;

            OrderCreatedEvent? orderEvent;

            try
            {
                orderEvent = JsonSerializer.Deserialize<OrderCreatedEvent>(body);
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "Invalid JSON received for message {MessageId}.", messageId);

                await SendToDeadLetterAsync(
                    messageId,
                    messageType,
                    body,
                    headers,
                    cancellationToken);

                await AcknowledgeAsync(
                    channel,
                    eventArgs.DeliveryTag,
                    cancellationToken);

                return;
            }

            if (orderEvent == null ||
                !Guid.TryParse(messageId, out var rabbitMessageId) ||
                orderEvent.MessageId == Guid.Empty ||
                orderEvent.OrderId == Guid.Empty ||
                rabbitMessageId != orderEvent.MessageId ||
                orderEvent.Items == null)
            {
                _logger.LogWarning("Invalid OrderCreatedEvent received. Message {MessageId} will be dead-lettered.", messageId);

                await SendToDeadLetterAsync(
                    messageId,
                    messageType,
                    body,
                    headers,
                    cancellationToken);

                await AcknowledgeAsync(
                    channel,
                    eventArgs.DeliveryTag,
                    cancellationToken);

                return;
            }

            try
            {
                using var scope = _scopeFactory.CreateScope();

                var processor = scope.ServiceProvider.GetRequiredService<KitchenOrderProcessor>();

                var processed = await processor.ProcessMessageAsync(orderEvent, cancellationToken);

                if (processed)
                    _logger.LogInformation("Kitchen order {OrderId} processed successfully.", orderEvent.OrderId);
                else
                    _logger.LogInformation("Duplicate message {MessageId} ignored.", orderEvent.MessageId);

                await AcknowledgeAsync(channel, eventArgs.DeliveryTag, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to process order {OrderId}.", orderEvent.OrderId);

                await RetryOrDeadLetterAsync(
                    messageId,
                    messageType,
                    body,
                    headers,
                    cancellationToken);

                await AcknowledgeAsync(channel, eventArgs.DeliveryTag, cancellationToken);
            }
        }

        private async Task RetryOrDeadLetterAsync(string messageId, string messageType, byte[] body, IDictionary<string, object?>? headers, CancellationToken cancellationToken)
        {
            var retryCount = _retryPublisher.GetRetryCount(headers);

            if (retryCount < _settings.MaxRetryCount)
            {
                await _retryPublisher.PublishForRetryAsync(
                    messageId,
                    messageType,
                    body,
                    headers,
                    cancellationToken);

                _logger.LogWarning("Message {MessageId} scheduled for retry. Retry count: {RetryCount}", messageId, retryCount + 1);
            }
            else
            {
                await SendToDeadLetterAsync(
                    messageId,
                    messageType,
                    body,
                    headers,
                    cancellationToken);

                _logger.LogError("Message {MessageId} exceeded maximum retries and was sent to the dead-letter queue.", messageId);
            }
        }

        private async Task SendToDeadLetterAsync(string messageId, string messageType, byte[] body, IDictionary<string, object?>? headers, CancellationToken cancellationToken)
        {
            await _retryPublisher.PublishToDeadLetterAsync(
                messageId,
                messageType,
                body,
                headers,
                cancellationToken);
        }

        private static async Task AcknowledgeAsync(IChannel channel, ulong deliveryTag, CancellationToken cancellationToken)
        {
            await channel.BasicAckAsync(deliveryTag: deliveryTag, multiple: false, cancellationToken: cancellationToken);
        }
    }
}