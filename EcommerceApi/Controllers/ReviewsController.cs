using EcommerceApi.Data;
using EcommerceApi.DTOs;
using EcommerceApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EcommerceApi.Controllers
{
    [Route("api/products/{productId:int}/reviews")]
    [ApiController]
    public class ReviewsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public ReviewsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: api/products/5/reviews
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ReviewDto>>> GetReviews(int productId)
        {
            var reviews = await _context.Reviews
                .AsNoTracking()
                .Where(r => r.ProductId == productId)
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new ReviewDto
                {
                    Id = r.Id,
                    ProductId = r.ProductId,
                    Rating = r.Rating,
                    Comment = r.Comment,
                    UserName = r.UserName,
                    CreatedAt = r.CreatedAt
                })
                .ToListAsync();

            return Ok(reviews);
        }

        // POST: api/products/5/reviews  (لازم تسجيل دخول، والاسم بيتاخد من التوكن)
        [HttpPost]
        [Authorize]
        public async Task<ActionResult<ReviewDto>> AddReview(int productId, [FromBody] ReviewCreateDto dto)
        {
            var productExists = await _context.Products.AnyAsync(p => p.Id == productId);
            if (!productExists)
                return NotFound(new { message = "Product not found" });

            var userName = User.FindFirstValue(ClaimTypes.Name);
            if (string.IsNullOrWhiteSpace(userName))
            {
                var email = User.FindFirstValue(ClaimTypes.Email) ?? "Customer";
                userName = email.Split('@')[0];
            }

            var review = new Review
            {
                ProductId = productId,
                Rating = dto.Rating,
                Comment = dto.Comment.Trim(),
                UserName = userName,
                CreatedAt = DateTime.UtcNow
            };

            _context.Reviews.Add(review);
            await _context.SaveChangesAsync();

            return Ok(new ReviewDto
            {
                Id = review.Id,
                ProductId = review.ProductId,
                Rating = review.Rating,
                Comment = review.Comment,
                UserName = review.UserName,
                CreatedAt = review.CreatedAt
            });
        }
    }
}
