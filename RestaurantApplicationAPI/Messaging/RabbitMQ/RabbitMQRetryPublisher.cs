using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RestaurantApplicationAPI.Configuration;

namespace RestaurantApplicationAPI.Messaging.RabbitMQ
{
    public class RabbitMQRetryPublisher
    {
        private const string RetryCountHeader = "x-retry-count";

        private readonly RabbitMQConnection _rabbitMQConnection;
        private readonly RabbitMQSettings _settings;

        public RabbitMQRetryPublisher(RabbitMQConnection rabbitMQConnection, IOptions<RabbitMQSettings> options)
        {
            _rabbitMQConnection = rabbitMQConnection;
            _settings = options.Value;
        }

        public async Task PublishForRetryAsync(string messageId, string messageType, byte[] body, IDictionary<string, object?>? headers, CancellationToken cancellationToken)
        {
            var retryCount = GetRetryCount(headers) + 1;

            var updatedHeaders = CopyHeaders(headers);
            updatedHeaders[RetryCountHeader] = retryCount;

            await PublishAsync(
                exchange: _settings.RetryExchangeName,
                routingKey: _settings.RetryRoutingKey,
                messageId: messageId,
                messageType: messageType,
                body: body,
                headers: updatedHeaders,
                cancellationToken: cancellationToken);
        }

        public async Task PublishToDeadLetterAsync(string messageId, string messageType, byte[] body, IDictionary<string, object?>? headers, CancellationToken cancellationToken)
        {
            var updatedHeaders = CopyHeaders(headers);

            await PublishAsync(
                exchange: _settings.DeadLetterExchangeName,
                routingKey: _settings.DeadLetterRoutingKey,
                messageId: messageId,
                messageType: messageType,
                body: body,
                headers: updatedHeaders,
                cancellationToken: cancellationToken);
        }

        public int GetRetryCount(IDictionary<string, object?>? headers)
        {
            if (headers == null || !headers.TryGetValue(RetryCountHeader, out var value) || value == null)
                return 0;

            return value switch
            {
                int number => number,
                long number => checked((int)number),
                byte number => number,
                sbyte number => number,
                short number => number,
                _ => 0
            };
        }

        #region Private Declarations

        private async Task PublishAsync(string exchange, string routingKey, string messageId, string messageType, byte[] body, IDictionary<string, object?> headers, CancellationToken cancellationToken)
        {
            var connection = await _rabbitMQConnection.GetConnectionAsync(cancellationToken);

            var channel = await connection.CreateChannelAsync(
                new CreateChannelOptions(
                    publisherConfirmationsEnabled: true,
                    publisherConfirmationTrackingEnabled: true),
                cancellationToken);

            await using (channel)
            {
                var properties = new BasicProperties
                {
                    Persistent = true,
                    MessageId = messageId,
                    Type = messageType,
                    ContentType = "application/json",
                    Headers = headers
                };

                await channel.BasicPublishAsync(
                    exchange: exchange,
                    routingKey: routingKey,
                    mandatory: true,
                    basicProperties: properties,
                    body: body,
                    cancellationToken: cancellationToken);
            }
        }

        private static IDictionary<string, object?> CopyHeaders(IDictionary<string, object?>? headers)
        {
            return headers == null ? new Dictionary<string, object?>() : new Dictionary<string, object?>(headers);
        }

        #endregion
    }
}