using RestaurantApplicationAPI.Messaging.Contracts;
using RestaurantApplicationAPI.RepositoryContracts;

namespace RestaurantApplicationAPI.Messaging.Outbox
{
    public class OutboxBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<OutboxBackgroundService> _logger;
        private const int BatchSize = 10;

        public OutboxBackgroundService(IServiceScopeFactory scopeFactory, ILogger<OutboxBackgroundService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Outbox Background Service started.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();

                    var outboxRepository = scope.ServiceProvider.GetRequiredService<IOutboxRepository>();
                    var publisher = scope.ServiceProvider.GetRequiredService<IMessagePublisher>();
                    var messages = await outboxRepository.GetPendingMessagesAsync(BatchSize, stoppingToken);

                    foreach (var message in messages)
                    {
                        try
                        {
                            await publisher.PublishAsync(
                                message.Id,
                                message.Type,
                                message.Payload,
                                stoppingToken);

                            await outboxRepository.MarkAsProcessedAsync(
                                message.Id,
                                DateTime.UtcNow,
                                stoppingToken);

                            _logger.LogInformation("Outbox message {MessageId} published successfully.", message.Id);
                        }
                        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch (Exception ex)
                        {
                            int retryCount = message.RetryCount + 1;

                            double delaySeconds = Math.Min(300, 5 * Math.Pow(2, retryCount - 1));

                            DateTime nextAttemptAt = DateTime.UtcNow.AddSeconds(delaySeconds);

                            await outboxRepository.MarkAsFailedAsync(
                                message.Id,
                                retryCount,
                                nextAttemptAt,
                                ex.Message,
                                stoppingToken);

                            _logger.LogWarning(ex, "Failed to publish message {MessageId}. Retry attempt: {RetryCount}. Next attempt: {NextAttemptAt}", message.Id, retryCount, nextAttemptAt);
                        }
                    }
                }
                catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred while processing Outbox messages.");
                }

                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }

            _logger.LogInformation("Outbox Background Service stopped.");
        }
    }
}