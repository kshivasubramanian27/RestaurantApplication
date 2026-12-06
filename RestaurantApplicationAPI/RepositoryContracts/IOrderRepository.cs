using RestaurantApplicationAPI.Messaging.Outbox;
using RestaurantApplicationAPI.Models;
using RestaurantApplicationAPI.Utilities;

namespace RestaurantApplicationAPI.RepositoryContracts
{
    public interface IOrderRepository
    {
        Task<ServiceResult<bool>> CreateOrderAsync(Order order, OutboxMessage outboxMessage);
    }
}