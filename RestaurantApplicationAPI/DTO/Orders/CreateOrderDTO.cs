using System.ComponentModel.DataAnnotations;

namespace RestaurantApplicationAPI.DTO.Orders
{
    public class CreateOrderDTO
    {
        [Required]
        [MinLength(1, ErrorMessage = "At least one item is required.")]

        public List<CreateOrderItemDTO> Items { get; set; } = new();
    }
}