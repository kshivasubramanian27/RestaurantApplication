using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RestaurantApplicationAPI.Configuration;

namespace RestaurantApplicationAPI.Messaging.RabbitMQ
{
    public class RabbitMQConnection : IAsyncDisposable
    {
        private readonly ConnectionFactory _factory;
        private IConnection? _connection;

        public RabbitMQConnection(IOptions<RabbitMQSettings> options)
        {
            var settings = options.Value;

            _factory = new ConnectionFactory
            {
                HostName = settings.HostName,
                Port = settings.Port,
                UserName = settings.UserName,
                Password = settings.Password,

                AutomaticRecoveryEnabled = true,
                NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
            };
        }

        public async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken)
        {
            if (_connection?.IsOpen == true)
                return _connection;

            _connection = await _factory.CreateConnectionAsync(cancellationToken);

            return _connection;
        }

        public async ValueTask DisposeAsync()
        {
            if (_connection != null)
            {
                await _connection.DisposeAsync();
            }
        }
    }
}