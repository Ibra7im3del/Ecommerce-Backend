using EcommerceApi.Constants;
using EcommerceApi.DTOs;
using EcommerceApi.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using EcommerceApi.Services;

namespace EcommerceApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IConfiguration _configuration;
        private readonly EmailService _emailService;

        public AuthController(
            UserManager<ApplicationUser> userManager,
            IConfiguration configuration,
            EmailService emailService)
        {
            _userManager = userManager;
            _configuration = configuration;
            _emailService = emailService;
        }

        // POST: api/auth/register
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterDto dto)
        {
            var userExists = await _userManager.FindByEmailAsync(dto.Email);
            if (userExists != null)
                return BadRequest(new AuthResponseDto { Message = "This email is already registered!" });

            var user = new ApplicationUser
            {
                UserName = dto.Email,
                Email = dto.Email,
                FullName = dto.FullName.Trim()
            };

            var result = await _userManager.CreateAsync(user, dto.Password);

            if (!result.Succeeded)
            {
                var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                return BadRequest(new AuthResponseDto { Message = errors });
            }

            await _userManager.AddToRoleAsync(user, AppRoles.Customer);

            var (token, expiresOn) = await GenerateJwtToken(user);

            return Ok(new AuthResponseDto
            {
                IsAuthenticated = true,
                Message = "The account has been successfully created!",
                Email = user.Email!,
                Username = user.FullName,
                Token = token,
                ExpiresOn = expiresOn
            });
        }

        // POST: api/auth/login
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDto dto)
        {
            var user = await _userManager.FindByEmailAsync(dto.Email);
            if (user == null)
                return Unauthorized(new AuthResponseDto { Message = "Incorrect email or password!" });

            if (await _userManager.IsLockedOutAsync(user))
                return StatusCode(StatusCodes.Status429TooManyRequests,
                    new AuthResponseDto { Message = "Too many failed attempts. Try again in a few minutes." });

            if (!await _userManager.CheckPasswordAsync(user, dto.Password))
            {
                await _userManager.AccessFailedAsync(user);
                return Unauthorized(new AuthResponseDto { Message = "Incorrect email or password!" });
            }

            await _userManager.ResetAccessFailedCountAsync(user);

            var (token, expiresOn) = await GenerateJwtToken(user);

            return Ok(new AuthResponseDto
            {
                IsAuthenticated = true,
                Message = "Logged in successfully!",
                Email = user.Email!,
                Username = user.FullName,
                Token = token,
                ExpiresOn = expiresOn
            });
        }

        // POST: api/auth/forgot-password  (نفس الرد دايماً عشان محدش يعرف مين مسجل)
        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordDto dto)
        {
            var user = await _userManager.FindByEmailAsync(dto.Email);

            if (user != null && _emailService.IsConfigured)
            {
                var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                var baseUrl = (_configuration["Frontend:BaseUrl"] ?? "http://localhost:5173").TrimEnd('/');
                var link = $"{baseUrl}/reset-password?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(token)}";
                var safeLink = System.Net.WebUtility.HtmlEncode(link);

                var html = $@"<div dir=""rtl"" style=""font-family:Arial,sans-serif;max-width:480px;margin:auto"">
  <h2>إعادة تعيين كلمة المرور</h2>
  <p>وصلنا طلب لإعادة تعيين كلمة المرور لحسابك في E-Store.</p>
  <p><a href=""{safeLink}"" style=""display:inline-block;background:#fde047;color:#0f172a;padding:12px 24px;border-radius:999px;text-decoration:none;font-weight:bold"">اختار كلمة مرور جديدة</a></p>
  <p style=""color:#64748b;font-size:13px"">لو مطلبتش ده، تجاهل الرسالة وحسابك هيفضل زي ما هو. الرابط صالح لفترة محدودة.</p>
</div>";

                await _emailService.SendAsync(user.Email!, "إعادة تعيين كلمة المرور - E-Store", html);
            }

            return Ok(new { message = "If this email is registered, a reset link has been sent." });
        }

        // POST: api/auth/reset-password
        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDto dto)
        {
            var user = await _userManager.FindByEmailAsync(dto.Email);
            if (user == null)
                return BadRequest(new { message = "Invalid or expired link." });

            var result = await _userManager.ResetPasswordAsync(user, dto.Token, dto.NewPassword);
            if (!result.Succeeded)
            {
                var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                return BadRequest(new { message = errors });
            }

            // لو الحساب كان مقفول بسبب محاولات فاشلة نفتحه
            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);

            return Ok(new { message = "Password has been reset." });
        }

        private async Task<(string Token, DateTime ExpiresOn)> GenerateJwtToken(ApplicationUser user)
        {
            var authClaims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(ClaimTypes.Email, user.Email!),
                new Claim(ClaimTypes.Name, user.FullName),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            var userRoles = await _userManager.GetRolesAsync(user);
            foreach (var role in userRoles)
            {
                authClaims.Add(new Claim(ClaimTypes.Role, role));
            }

            var authSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));

            var days = double.Parse(_configuration["Jwt:DurationInDays"] ?? "7", CultureInfo.InvariantCulture);
            var expiresOn = DateTime.UtcNow.AddDays(days);

            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                audience: _configuration["Jwt:Audience"],
                expires: expiresOn,
                claims: authClaims,
                signingCredentials: new SigningCredentials(authSigningKey, SecurityAlgorithms.HmacSha256)
            );

            return (new JwtSecurityTokenHandler().WriteToken(token), expiresOn);
        }
    }
}
