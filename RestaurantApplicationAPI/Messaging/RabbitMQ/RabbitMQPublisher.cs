using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RestaurantApplicationAPI.Configuration;
using RestaurantApplicationAPI.Messaging.Contracts;

namespace RestaurantApplicationAPI.Messaging.RabbitMQ
{
    public class RabbitMQPublisher : IMessagePublisher
    {
        private readonly RabbitMQConnection _connection;
        private readonly RabbitMQSettings _settings;

        public RabbitMQPublisher(RabbitMQConnection connection, IOptions<RabbitMQSettings> options)
        {
            _connection = connection;
            _settings = options.Value;
        }

        public async Task PublishAsync(Guid messageId, string messageType, string payload, CancellationToken cancellationToken)
        {
            var connection = await _connection.GetConnectionAsync(cancellationToken);

            var channelOptions = new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);

            await using var channel = await connection.CreateChannelAsync(channelOptions, cancellationToken: cancellationToken);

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
                cancellationToken: cancellationToken);

            await channel.QueueBindAsync(
                queue: _settings.QueueName,
                exchange: _settings.ExchangeName,
                routingKey: _settings.RoutingKey,
                cancellationToken: cancellationToken);

            var body = System.Text.Encoding.UTF8.GetBytes(payload);

            var properties = new BasicProperties
            {
                Persistent = true,
                MessageId = messageId.ToString(),
                ContentType = "application/json",
                Type = messageType
            };

            await channel.BasicPublishAsync(
                exchange: _settings.ExchangeName,
                routingKey: _settings.RoutingKey,
                mandatory: true,
                basicProperties: properties,
                body: body,
                cancellationToken: cancellationToken);
        }
    }
}