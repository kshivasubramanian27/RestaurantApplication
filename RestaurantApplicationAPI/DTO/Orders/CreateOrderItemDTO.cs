using System.ComponentModel.DataAnnotations;

namespace RestaurantApplicationAPI.DTO.Orders
{
    public class CreateOrderItemDTO
    {
        [Required]
        [StringLength(200)]
        public string ItemName { get; set; } = string.Empty;

        [Range(1, int.MaxValue)]
        public int Quantity { get; set; }
    }
}