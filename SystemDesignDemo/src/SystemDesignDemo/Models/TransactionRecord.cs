using System;

namespace SystemDesignDemo.Models
{
    // Bản ghi lịch sử giao dịch CAP (mô phỏng)
    public class TransactionRecord
    {
        public Guid Id { get; set; }
        public string SourceNode { get; set; } = null!;
        public string TargetNode { get; set; } = null!;
        public long Amount { get; set; }
        public string Mode { get; set; } = "CP"; // CP hoặc AP
        public bool IsSynced { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    }
}
