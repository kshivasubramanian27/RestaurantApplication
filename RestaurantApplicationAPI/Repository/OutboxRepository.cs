using Microsoft.EntityFrameworkCore;
using RestaurantApplicationAPI.DBContext;
using RestaurantApplicationAPI.Messaging.Outbox;
using RestaurantApplicationAPI.RepositoryContracts;

namespace RestaurantApplicationAPI.Repository
{
    public class OutboxRepository : IOutboxRepository
    {
        private readonly ApplicationDBContext _context;

        public OutboxRepository(ApplicationDBContext context)
        {
            _context = context;
        }

        public async Task<List<OutboxMessage>> GetPendingMessagesAsync(int batchSize, CancellationToken cancellationToken)
        {
            var currentTime = DateTime.UtcNow;

            return await _context.OutboxMessages
                .AsNoTracking()
                .Where(x =>
                    x.ProcessedAt == null &&
                    (x.NextAttemptAt == null ||
                     x.NextAttemptAt <= currentTime))
                .OrderBy(x => x.CreatedAt)
                .Take(batchSize)
                .ToListAsync(cancellationToken);
        }

        public async Task MarkAsProcessedAsync(Guid messageId, DateTime processedAt, CancellationToken cancellationToken)
        {
            var message = await _context.OutboxMessages
                .FirstOrDefaultAsync(
                    x => x.Id == messageId,
                    cancellationToken);

            if (message == null)
                return;

            message.ProcessedAt = processedAt;
            message.Error = null;
            message.NextAttemptAt = null;

            await _context.SaveChangesAsync(cancellationToken);
        }

        public async Task MarkAsFailedAsync(Guid messageId, int retryCount, DateTime nextAttemptAt, string error, CancellationToken cancellationToken)
        {
            var message = await _context.OutboxMessages
                .FirstOrDefaultAsync(
                    x => x.Id == messageId,
                    cancellationToken);

            if (message == null)
                return;

            message.RetryCount = retryCount;
            message.NextAttemptAt = nextAttemptAt;
            message.Error = error;

            await _context.SaveChangesAsync(cancellationToken);
        }
    }
}