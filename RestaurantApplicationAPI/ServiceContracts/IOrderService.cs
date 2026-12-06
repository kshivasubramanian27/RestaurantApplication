using RestaurantApplicationAPI.DTO.Orders;
using RestaurantApplicationAPI.Utilities;

namespace RestaurantApplicationAPI.ServiceContracts
{
    public interface IOrderService
    {
        Task<ServiceResult<Guid>> CreateOrderAsync(CreateOrderDTO request);
    }
}