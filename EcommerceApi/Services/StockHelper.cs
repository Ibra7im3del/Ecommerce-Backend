using EcommerceApi.Data;
using EcommerceApi.Entities;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Services
{
    public static class StockHelper
    {
        // رجّع المخزون لو الدفع فشل أو الطلب انتهت مهلته (مفيش SaveChanges هنا)
        public static async Task RestoreAsync(ApplicationDbContext context, Order order)
        {
            var ids = order.orderItems.Select(i => i.ProductId).Distinct().ToList();
            var products = await context.Products.Where(p => ids.Contains(p.Id)).ToListAsync();

            foreach (var item in order.orderItems)
            {
                var product = products.FirstOrDefault(p => p.Id == item.ProductId);
                if (product != null) product.StockQuantity += item.Quantity;
            }
        }

        // احجز المخزون تاني (لإعادة محاولة الدفع). بترجّع رسالة خطأ أو null لو تمام
        public static async Task<string?> TryReserveAsync(ApplicationDbContext context, Order order)
        {
            var ids = order.orderItems.Select(i => i.ProductId).Distinct().ToList();
            var products = await context.Products.Where(p => ids.Contains(p.Id)).ToListAsync();

            foreach (var item in order.orderItems)
            {
                var product = products.FirstOrDefault(p => p.Id == item.ProductId);
                if (product == null)
                    return $"\"{item.ProductName}\" is no longer available.";
                if (product.StockQuantity < item.Quantity)
                    return $"Not enough stock for \"{product.Name}\". Available: {product.StockQuantity}.";
            }

            foreach (var item in order.orderItems)
                products.First(p => p.Id == item.ProductId).StockQuantity -= item.Quantity;

            return null;
        }
    }
}
