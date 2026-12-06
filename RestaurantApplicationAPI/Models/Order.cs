namespace RestaurantApplicationAPI.Models
{
    public class Order
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public string Status { get; set; } = "Pending";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
    }
}