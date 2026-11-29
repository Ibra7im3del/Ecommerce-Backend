using System.ComponentModel.DataAnnotations;

namespace EcommerceApi.DTOs
{
    public class WishlistAddDto
    {
        [Range(1, int.MaxValue)]
        public int ProductId { get; set; }
    }

    public class WishlistItemDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public ProductDto Product { get; set; } = new();
    }
}
