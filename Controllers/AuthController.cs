using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;  
using TestCoreApp.DTOs;
using TestCoreApp.Models;

namespace TestCoreApp.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;

        // حقن قاعدة البيانات والإعدادات
        public AuthController(AppDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        // مسار POST /api/Auth/register: إنشاء حساب
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterDto dto)
        {
            // 1. التحقق مما إذا كان الإيميل مستخدماً مسبقاً في قاعدة البيانات
            bool emailExists = await _context.Users.AnyAsync(u => u.Email == dto.Email);
            if (emailExists)
            {
                return BadRequest(new { message = "This email is already registered." });
            }

            // 2. تشفير كلمة المرور قبل تخزينها
            string hashedPassword = BCrypt.Net.BCrypt.HashPassword(dto.Password);

            // 3. إنشاء كائن المستخدم الجديد وربطه بجدول Users
            var newUser = new User
            {
                FirstName = dto.FirstName,
                LastName = dto.LastName,
                Email = dto.Email,
                PasswordHash = hashedPassword
            };

            // 4. إضافة المستخدم وحفظ التغييرات في MySQL
            _context.Users.Add(newUser);
            await _context.SaveChangesAsync();

            // 5. إرجاع رد النجاح للفرونت إند مع بيانات المستخدم (بدون كلمة السر)
            return Ok(new
            {
                message = "Account created successfully!",
                user = new
                {
                    id = newUser.Id,
                    firstName = newUser.FirstName,
                    lastName = newUser.LastName,
                    email = newUser.Email
                }
            });
        }

        // مسار POST /api/Auth/login: تسجيل الدخول وتوليد JWT Token
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDto dto)
        {
            // 1. البحث عن المستخدم بالإيميل
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == dto.Email);
            if (user == null)
            {
                return Unauthorized(new { message = "البريد الإلكتروني أو كلمة المرور غير صحيحة" });
            }

            // 2. التحقق من كلمة المرور المشفرة
            bool isPasswordValid = BCrypt.Net.BCrypt.Verify(dto.Password, user.PasswordHash);
            if (!isPasswordValid)
            {
                return Unauthorized(new { message = "البريد الإلكتروني أو كلمة المرور غير صحيحة" });
            }

            // 3. توليد JWT Token وإرجاعه للفرونت إند
            var token = GenerateJwtToken(user);

            return Ok(new
            {
                message = "تم تسجيل الدخول بنجاح",
                token = token,
                user = new
                {
                    id = user.Id,
                    firstName = user.FirstName,
                    lastName = user.LastName,
                    email = user.Email
                }
            });
        }

        // دالة مساعدة لتوليد JWT Token
        private string GenerateJwtToken(User user)
        {
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Name, $"{user.FirstName} {user.LastName}")
            };

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                audience: _configuration["Jwt:Audience"],
                claims: claims,
                expires: DateTime.UtcNow.AddHours(2),
                signingCredentials: creds
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}