using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestCoreApp.DTOs; // لو عندك مجلد DTOs باسم تاني أو بملف Models، عدّل هالسطر أو احذفه
using TestCoreApp.Models;

namespace TestCoreApp.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class TransactionsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public TransactionsController(AppDbContext context)
        {
            _context = context;
        }

        // دالة مساعدة لجلب رقم المستخدم (UserId) من التوكن
        private int? GetUserIdFromToken()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                              ?? User.FindFirst("id")?.Value
                              ?? User.FindFirst("sub")?.Value;

            if (int.TryParse(userIdClaim, out int userId))
            {
                return userId;
            }
            return null;
        }

        // 1. إضافة معاملة جديدة: POST /api/Transactions
        [HttpPost]
        public async Task<IActionResult> AddTransaction([FromBody] CreateTransactionDto dto)
        {
            var userId = GetUserIdFromToken();
            if (userId == null)
                return Unauthorized(new { message = "توكن غير صالح." });

            // جلب الفئة (Category) من جدول categories للتأكد أنها موجودة ولأخذ اسمها
            var category = await _context.Categories.FirstOrDefaultAsync(c => c.Id == dto.CategoryId);
            if (category == null)
                return BadRequest(new { message = "نوع المعاملة المختار غير موجود." });

            // تحديد income / expense بناءً على إشارة السعر
            string transactionType = dto.Price >= 0 ? "income" : "expense";

            var transaction = new Transaction
            {
                UserId = userId.Value,
                CategoryId = dto.CategoryId,
                Name = dto.Name,
                Price = Math.Abs(dto.Price), // يحفظ الرقم موجب دائماً لتجنب خطأ قيد الداتابيز
                Type = transactionType,
                TransactionDate = dto.TransactionDate
            };

            _context.Transactions.Add(transaction);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "تم حفظ المعاملة بنجاح.",
                id = transaction.Id,
                type = category.Name, // يرجع اسم الفئة (Food / Salary / ...)
                transactionType = transaction.Type
            });
        }

        // 2. جلب معاملات المستخدم فقط: GET /api/Transactions
        [HttpGet]
        public async Task<IActionResult> GetMyTransactions()
        {
            var userId = GetUserIdFromToken();
            if (userId == null)
                return Unauthorized(new { message = "توكن غير صالح." });

            var transactions = await _context.Transactions
                .Include(t => t.Category)
                .Where(t => t.UserId == userId.Value)
                .OrderByDescending(t => t.TransactionDate)
                .Select(t => new
                {
                    id = t.Id,
                    name = t.Name,
                    price = t.Price,
                    // هنا التعديل: يرجّع اسم الفئة (Food / Salary / ...) في عمود type
                    type = t.Category != null ? t.Category.Name : t.Type,
                    transactionType = t.Type, // (income / expense) لو احتجتوها
                    transactionDate = t.TransactionDate,
                    categoryId = t.CategoryId,
                    categoryName = t.Category != null ? t.Category.Name : ""
                })
                .ToListAsync();

            return Ok(transactions);
        }

        // 3. حذف معاملة محددة تخص المستخدم فقط: DELETE /api/Transactions/{id}
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteTransaction(int id)
        {
            var userId = GetUserIdFromToken();
            if (userId == null)
                return Unauthorized(new { message = "توكن غير صالح." });

            var transaction = await _context.Transactions
                .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId.Value);

            if (transaction == null)
                return NotFound(new { message = "المعاملة غير موجودة أو لا تملك صلاحية حذفها." });

            _context.Transactions.Remove(transaction);
            await _context.SaveChangesAsync();

            return Ok(new { message = "تم حذف المعاملة بنجاح." });
        }
    }
}
