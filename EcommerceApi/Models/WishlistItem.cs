using System.ComponentModel.DataAnnotations;

namespace EcommerceApi.Models
{
    public class WishlistItem
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public Product? Product { get; set; }

        [MaxLength(450)]
        public string UserId { get; set; } = string.Empty;
    }
}
