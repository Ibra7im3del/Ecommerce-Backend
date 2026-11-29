using EcommerceApi.Data;
using EcommerceApi.DTOs;
using EcommerceApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EcommerceApi.Controllers
{
    [Route("api/wishlist")]
    [ApiController]
    [Authorize]
    public class WishlistController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public WishlistController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: api/wishlist  (مفضلة المستخدم الحالي بس)
        [HttpGet]
        public async Task<ActionResult<IEnumerable<WishlistItemDto>>> GetWishlist()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var items = await _context.WishlistItems
                .AsNoTracking()
                .Include(w => w.Product)
                    .ThenInclude(p => p!.Category)
                .Where(w => w.UserId == userId && w.Product != null)
                .OrderByDescending(w => w.Id)
                .ToListAsync();

            return Ok(items.Select(w => new WishlistItemDto
            {
                Id = w.Id,
                ProductId = w.ProductId,
                Product = ProductMapper.ToDto(w.Product!)
            }));
        }

        // POST: api/wishlist   body: { "productId": 5 }
        [HttpPost]
        public async Task<ActionResult<WishlistItemDto>> AddToWishlist([FromBody] WishlistAddDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

            var product = await _context.Products
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.Id == dto.ProductId);

            if (product == null)
                return NotFound(new { message = "Product not found" });

            var item = await _context.WishlistItems
                .FirstOrDefaultAsync(w => w.UserId == userId && w.ProductId == dto.ProductId);

            if (item == null)
            {
                item = new WishlistItem { ProductId = dto.ProductId, UserId = userId };
                _context.WishlistItems.Add(item);
                await _context.SaveChangesAsync();
            }

            return Ok(new WishlistItemDto
            {
                Id = item.Id,
                ProductId = item.ProductId,
                Product = ProductMapper.ToDto(product)
            });
        }

        // DELETE: api/wishlist/5   (5 = productId)
        [HttpDelete("{productId:int}")]
        public async Task<IActionResult> RemoveFromWishlist(int productId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var item = await _context.WishlistItems
                .FirstOrDefaultAsync(w => w.UserId == userId && w.ProductId == productId);

            if (item == null)
                return NotFound(new { message = "Item not found" });

            _context.WishlistItems.Remove(item);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Removed successfully" });
        }
    }
}
