namespace RestaurantApplicationAPI.Messaging.Events
{
    public class OrderCreatedEvent
    {
        public Guid MessageId { get; set; }

        public Guid OrderId { get; set; }

        public DateTime CreatedAt { get; set; }

        public List<OrderCreatedItem> Items { get; set; } = new();
    }

    public class OrderCreatedItem
    {
        public string ItemName { get; set; } = string.Empty;

        public int Quantity { get; set; }
    }
}