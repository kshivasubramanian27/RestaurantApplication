
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RestaurantApplicationAPI.Configuration;

namespace RestaurantApplicationAPI.Messaging.RabbitMQ
{
    public class RabbitMQTopology
    {
        private readonly RabbitMQConnection _rabbitMQConnection;
        private readonly RabbitMQSettings _settings;

        public RabbitMQTopology(RabbitMQConnection rabbitMQConnection, IOptions<RabbitMQSettings> options)
        {
            _rabbitMQConnection = rabbitMQConnection;
            _settings = options.Value;
        }

        public async Task DeclareTopologyAsync(CancellationToken cancellationToken)
        {
            var connection = await _rabbitMQConnection.GetConnectionAsync(cancellationToken);

            await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

            await channel.ExchangeDeclareAsync(
                exchange: _settings.ExchangeName,
                type: ExchangeType.Direct,
                durable: true,
                cancellationToken: cancellationToken);

            await channel.QueueDeclareAsync(
                queue: _settings.QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: cancellationToken);

            await channel.QueueBindAsync(
                queue: _settings.QueueName,
                exchange: _settings.ExchangeName,
                routingKey: _settings.RoutingKey,
                cancellationToken: cancellationToken);

            await channel.ExchangeDeclareAsync(
                exchange: _settings.RetryExchangeName,
                type: ExchangeType.Direct,
                durable: true,
                cancellationToken: cancellationToken);

            var retryQueueArguments = new Dictionary<string, object?>
            {
                ["x-message-ttl"] = _settings.RetryDelayMilliseconds,
                ["x-dead-letter-exchange"] = _settings.ExchangeName,
                ["x-dead-letter-routing-key"] = _settings.RoutingKey
            };

            await channel.QueueDeclareAsync(
                queue: _settings.RetryQueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: retryQueueArguments,
                cancellationToken: cancellationToken);

            await channel.QueueBindAsync(
                queue: _settings.RetryQueueName,
                exchange: _settings.RetryExchangeName,
                routingKey: _settings.RetryRoutingKey,
                cancellationToken: cancellationToken);

            await channel.ExchangeDeclareAsync(
                exchange: _settings.DeadLetterExchangeName,
                type: ExchangeType.Direct,
                durable: true,
                cancellationToken: cancellationToken);

            await channel.QueueDeclareAsync(
                queue: _settings.DeadLetterQueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: cancellationToken);

            await channel.QueueBindAsync(
                queue: _settings.DeadLetterQueueName,
                exchange: _settings.DeadLetterExchangeName,
                routingKey: _settings.DeadLetterRoutingKey,
                cancellationToken: cancellationToken);
        }
    }
}