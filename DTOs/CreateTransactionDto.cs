using System;
using System.ComponentModel.DataAnnotations;

namespace TestCoreApp.DTOs
{
    public class CreateTransactionDto
    {
        [Required]
        public string Name { get; set; } = string.Empty;

        [Required]
        public decimal Price { get; set; }

        [Required]
        public DateOnly TransactionDate { get; set; } 

        [Required]
        public int CategoryId { get; set; } 
    }
}
