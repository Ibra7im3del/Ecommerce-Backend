using EcommerceApi.Constants;
using EcommerceApi.Data;
using EcommerceApi.DTOs;
using EcommerceApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace EcommerceApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ProductsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public ProductsController(ApplicationDbContext context)
        {
            _context = context;
        }

        private static readonly Expression<Func<Product, ProductDto>> ToProductDto = p => new ProductDto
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

        // GET: api/products
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ProductDto>>> GetProducts()
        {
            var products = await _context.Products
                .AsNoTracking()
                .OrderBy(p => p.Id)
                .Select(ToProductDto)
                .ToListAsync();

            return Ok(products);
        }

        // GET: api/products/search?search=&category=&page=1&pageSize=16&sort=newest
        [HttpGet("search")]
        public async Task<ActionResult<PagedResult<ProductDto>>> Search(
            [FromQuery] string? search,
            [FromQuery] string? category,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 16,
            [FromQuery] string? sort = null)
        {
            page = Math.Max(page, 1);
            pageSize = Math.Clamp(pageSize, 1, 48);

            var query = _context.Products.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(category))
                query = query.Where(p => p.Category != null && p.Category.Name == category);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(p =>
                    p.Name.Contains(term) || p.NameAr.Contains(term) ||
                    p.Description.Contains(term) || p.DescriptionAr.Contains(term));
            }

            var total = await query.CountAsync();

            query = string.Equals(sort, "newest", StringComparison.OrdinalIgnoreCase)
                ? query.OrderByDescending(p => p.Id)
                : query.OrderBy(p => p.Id);

            var items = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(ToProductDto)
                .ToListAsync();

            return Ok(new PagedResult<ProductDto>
            {
                Items = items,
                Total = total,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(total / (double)pageSize)
            });
        }

        // GET: api/products/category-summary  (اسم التصنيف + عدد منتجاته + صورة أول منتج)
        [HttpGet("category-summary")]
        public async Task<IActionResult> GetCategorySummary()
        {
            var summary = await _context.categories
                .AsNoTracking()
                .Where(c => c.products.Any())
                .OrderBy(c => c.Id)
                .Select(c => new
                {
                    name = c.Name,
                    count = c.products.Count(),
                    image = c.products.OrderBy(p => p.Id).Select(p => p.PictureUrl).FirstOrDefault()
                })
                .ToListAsync();

            return Ok(summary);
        }

        // GET: api/products/5
        [HttpGet("{id:int}")]
        public async Task<ActionResult<ProductDto>> GetProduct(int id)
        {
            var product = await _context.Products
                .AsNoTracking()
                .Where(p => p.Id == id)
                .Select(ToProductDto)
                .FirstOrDefaultAsync();

            if (product == null)
                return NotFound(new { message = "Product not found" });

            return Ok(product);
        }

        // GET: api/products/5/related  (منتجات من نفس التصنيف بس، بترتيب عشوائي، وبحد أقصى 4)
        [HttpGet("{id:int}/related")]
        public async Task<ActionResult<IEnumerable<ProductDto>>> GetRelatedProducts(int id)
        {
            var current = await _context.Products
                .AsNoTracking()
                .Where(p => p.Id == id)
                .Select(p => new { p.Id, p.CategoryId })
                .FirstOrDefaultAsync();

            if (current == null)
                return NotFound(new { message = "Product not found" });

            var related = await _context.Products
                .AsNoTracking()
                .Where(p => p.Id != id && p.CategoryId == current.CategoryId)
                .OrderBy(p => Guid.NewGuid())
                .Take(4)
                .Select(ToProductDto)
                .ToListAsync();

            return Ok(related);
        }

        // POST: api/products
        [HttpPost]
        [Authorize(Roles = AppRoles.Admin)]
        public async Task<ActionResult<ProductDto>> CreateProduct(ProductCreateDto dto)
        {
            var category = await _context.categories.FindAsync(dto.CategoryId);
            if (category == null)
                return BadRequest(new { message = "Category Id Not Correct Or Not Found" });

            var product = new Product
            {
                Name = dto.Name,
                Description = dto.Description,
                NameAr = dto.NameAr,
                DescriptionAr = dto.DescriptionAr,
                Price = dto.Price,
                PictureUrl = dto.PictureUrl,
                StockQuantity = dto.StockQuantity,
                CategoryId = dto.CategoryId,
                Category = category
            };

            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetProduct), new { id = product.Id }, ProductMapper.ToDto(product));
        }

        // PUT: api/products/5
        [HttpPut("{id:int}")]
        [Authorize(Roles = AppRoles.Admin)]
        public async Task<ActionResult<ProductDto>> UpdateProduct(int id, ProductCreateDto dto)
        {
            var product = await _context.Products.Include(p => p.Category).FirstOrDefaultAsync(p => p.Id == id);
            if (product == null)
                return NotFound(new { message = "Product not found" });

            var category = await _context.categories.FindAsync(dto.CategoryId);
            if (category == null)
                return BadRequest(new { message = "Category Id Not Correct Or Not Found" });

            product.Name = dto.Name;
            product.Description = dto.Description;
            product.NameAr = dto.NameAr;
            product.DescriptionAr = dto.DescriptionAr;
            product.Price = dto.Price;
            product.PictureUrl = dto.PictureUrl;
            product.StockQuantity = dto.StockQuantity;
            product.CategoryId = dto.CategoryId;
            product.Category = category;

            await _context.SaveChangesAsync();

            return Ok(ProductMapper.ToDto(product));
        }

        // DELETE: api/products/5
        [HttpDelete("{id:int}")]
        [Authorize(Roles = AppRoles.Admin)]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
                return NotFound(new { message = "Product not found" });

            _context.Products.Remove(product);
            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}
