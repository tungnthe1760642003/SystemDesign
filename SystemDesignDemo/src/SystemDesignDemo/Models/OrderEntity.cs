using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace SystemDesignDemo.Models
{
    // PostgreSQL enum matching 'orders_status_enum'
    public enum OrderStatus
    {
        pending,
        completed,
        cancelled
    }

    // Ánh xạ tới bảng orders phân vùng
    [Table("orders")]
    public class OrderEntity
    {
        // Phân vùng theo RANGE yêu cầu PRIMARY KEY gồm cả trường phân vùng (created_at)
        [Column("id")]
        public Guid Id { get; set; }

        [Column("customer_id")]
        public string CustomerId { get; set; } = null!;

        [Column("product")]
        public string Product { get; set; } = null!;

        [Column("amount", TypeName = "decimal(10,2)")]
        public decimal Amount { get; set; }

        [Column("region")]
        public string Region { get; set; } = null!;

        [Column("status")]
        public OrderStatus Status { get; set; } = OrderStatus.pending;

        [Column("created_at")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
