using RestaurantApplicationAPI.DBContext;
using RestaurantApplicationAPI.Messaging.Outbox;
using RestaurantApplicationAPI.Models;
using RestaurantApplicationAPI.RepositoryContracts;
using RestaurantApplicationAPI.Utilities;

namespace RestaurantApplicationAPI.Repository
{
    public class OrderRepository : IOrderRepository
    {
        private readonly ApplicationDBContext _context;

        public OrderRepository(ApplicationDBContext context)
        {
            _context = context;
        }

        public async Task<ServiceResult<bool>> CreateOrderAsync(Order order, OutboxMessage outboxMessage)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                _context.Orders.Add(order);
                _context.OutboxMessages.Add(outboxMessage);

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return ServiceResult<bool>.SuccessResult(true);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();

                return ServiceResult<bool>.FailureResult(ex.Message, ServiceResultStatus.Error);
            }
        }
    }
}