using RestaurantApplicationAPI.Messaging.Outbox;

namespace RestaurantApplicationAPI.RepositoryContracts
{
    public interface IOutboxRepository
    {
        Task<List<OutboxMessage>> GetPendingMessagesAsync(int batchSize, CancellationToken cancellationToken);

        Task MarkAsProcessedAsync(Guid messageId, DateTime processedAt, CancellationToken cancellationToken);

        Task MarkAsFailedAsync(Guid messageId, int retryCount, DateTime nextAttemptAt, string error, CancellationToken cancellationToken);
    }
}