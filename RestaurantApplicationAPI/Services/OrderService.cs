using RestaurantApplicationAPI.DTO.Orders;
using RestaurantApplicationAPI.Messaging.Events;
using RestaurantApplicationAPI.Messaging.Outbox;
using RestaurantApplicationAPI.Models;
using RestaurantApplicationAPI.RepositoryContracts;
using RestaurantApplicationAPI.ServiceContracts;
using RestaurantApplicationAPI.Utilities;
using System.Text.Json;

namespace RestaurantApplicationAPI.Services
{
    public class OrderService : IOrderService
    {
        private readonly IOrderRepository _orderRepository;

        public OrderService(IOrderRepository orderRepository)
        {
            _orderRepository = orderRepository;
        }

        public async Task<ServiceResult<Guid>> CreateOrderAsync(CreateOrderDTO request)
        {
            var order = CreateNewOrderWithOrderItems(request);
            var orderEvent = CreateOrderEvent(order);
            var outboxMessage = CreateOrderOutboxMessage(orderEvent);

            var result = await _orderRepository.CreateOrderAsync(order, outboxMessage);

            if (!result.Success)
                return ServiceResult<Guid>.FailureResult(result.Error!, result.StatusCode);

            return ServiceResult<Guid>.SuccessResult(order.Id, ServiceResultStatus.Created);
        }

        #region Private Declarations

        private Order CreateNewOrderWithOrderItems(CreateOrderDTO createOrderDTO)
        {
            var order = new Order
            {
                Id = Guid.NewGuid(),
                Status = "Pending",
                CreatedAt = DateTime.UtcNow
            };

            foreach (var item in createOrderDTO.Items)
            {
                order.OrderItems.Add(new OrderItem
                {
                    Id = Guid.NewGuid(),
                    ItemName = item.ItemName,
                    Quantity = item.Quantity
                });
            }

            return order;
        }

        private OrderCreatedEvent CreateOrderEvent(Order order)
        {
            return new OrderCreatedEvent
            {
                MessageId = Guid.NewGuid(),
                OrderId = order.Id,
                CreatedAt = DateTime.UtcNow,

                Items = order.OrderItems.Select(x =>
                    new OrderCreatedItem
                    {
                        ItemName = x.ItemName,
                        Quantity = x.Quantity
                    }).ToList()
            };
        }

        private OutboxMessage CreateOrderOutboxMessage(OrderCreatedEvent orderEvent)
        {
            return new OutboxMessage
            {
                Id = orderEvent.MessageId,
                Type = nameof(OrderCreatedEvent),
                Payload = JsonSerializer.Serialize(orderEvent),
                CreatedAt = DateTime.UtcNow,
                RetryCount = 0
            };
        }

        #endregion
    }
}