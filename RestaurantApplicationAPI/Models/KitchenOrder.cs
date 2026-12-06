namespace RestaurantApplicationAPI.Models
{
    public class KitchenOrder
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public Guid OrderId { get; set; }

        public string ItemsJson { get; set; } = string.Empty;

        public string Status { get; set; } = "Received";

        public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
    }
}