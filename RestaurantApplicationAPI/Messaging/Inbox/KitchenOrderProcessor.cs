
using Microsoft.EntityFrameworkCore;
using RestaurantApplicationAPI.DBContext;
using RestaurantApplicationAPI.Messaging.Events;
using RestaurantApplicationAPI.Models;
using System.Text.Json;

namespace RestaurantApplicationAPI.Messaging.Inbox
{
    public class KitchenOrderProcessor
    {
        private readonly ApplicationDBContext _context;

        private const string ConsumerName = "KitchenOrderConsumer";

        public KitchenOrderProcessor(ApplicationDBContext context)
        {
            _context = context;
        }

        public async Task<bool> ProcessMessageAsync(OrderCreatedEvent orderEvent, CancellationToken cancellationToken)
        {
            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

                var alreadyProcessed = await IsMessageAlreadyProcessedAsync(orderEvent.MessageId, cancellationToken);

                if (alreadyProcessed)
                    return false;

                var inboxMessage = CreateInBoxMessage(orderEvent);
                var kitchenOrder = CreateKitchenOrder(orderEvent);

                _context.InboxMessages.Add(inboxMessage);
                _context.KitchenOrders.Add(kitchenOrder);

                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return true;
            }
            catch (Exception ex)
            {
                return false;
            }
        }

        #region Private Declarations

        private InboxMessage CreateInBoxMessage(OrderCreatedEvent orderEvent)
        {
            return new InboxMessage
            {
                Id = Guid.NewGuid(),
                MessageId = orderEvent.MessageId,
                ConsumerName = ConsumerName,
                ReceivedAt = DateTime.UtcNow,
                ProcessedAt = DateTime.UtcNow
            };
        }

        private KitchenOrder CreateKitchenOrder(OrderCreatedEvent orderEvent)
        {
            return new KitchenOrder
            {
                Id = Guid.NewGuid(),
                OrderId = orderEvent.OrderId,
                ItemsJson = JsonSerializer.Serialize(orderEvent.Items),
                Status = "Received",
                ReceivedAt = DateTime.UtcNow
            };
        }

        private async Task<bool> IsMessageAlreadyProcessedAsync(Guid messageId, CancellationToken cancellationToken)
        {
            return await _context.InboxMessages.AnyAsync(x => x.MessageId == messageId && x.ConsumerName == ConsumerName, cancellationToken);
        }

        #endregion
    }
}