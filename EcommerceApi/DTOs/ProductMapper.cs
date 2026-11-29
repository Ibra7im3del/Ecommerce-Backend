using EcommerceApi.Models;

namespace EcommerceApi.DTOs
{
    public static class ProductMapper
    {
        public static ProductDto ToDto(Product p) => new ProductDto
        {
            Id = p.Id,
            CategoryId = p.CategoryId,
            Name = p.Name,
            Description = p.Description,
            NameAr = p.NameAr,
            DescriptionAr = p.DescriptionAr,
            Price = p.Price,
            PictureUrl = p.PictureUrl,
            StockQuantity = p.StockQuantity,
            CategoryName = p.Category != null ? p.Category.Name : "Uncategorized"
        };
    }
}
