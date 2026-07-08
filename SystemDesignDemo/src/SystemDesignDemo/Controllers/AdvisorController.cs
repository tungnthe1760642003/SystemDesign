using System;
using Microsoft.AspNetCore.Mvc;

namespace SystemDesignDemo.Controllers
{
    [ApiController]
    [Route("api/advisor")]
    public class AdvisorController : ControllerBase
    {
        // GET /api/advisor/clarify: Trả về cấu trúc yêu cầu mẫu của hệ thống
        [HttpGet("clarify")]
        public IActionResult Clarify([FromQuery] string systemName = "E-Commerce Order System")
        {
            return Ok(new
            {
                step = "1. Requirements Clarification",
                system = systemName,
                functional = new[]
                {
                    "Place order / Purchase item",
                    "List personal orders history",
                    "Query order delivery status"
                },
                nonFunctional = new[]
                {
                    "Availability: 99.99% for writes, 99.999% for reads",
                    "Latency: Write P99 < 150ms, Read P99 < 20ms (Redis optimized)",
                    "Data Consistency: Strict consistency for checkout, eventual consistency for history log"
                }
            });
        }

        // GET /api/advisor/calculate: Tính toán nhẩm hạ tầng và đưa ra đề xuất Database
        [HttpGet("calculate")]
        public IActionResult Calculate([FromQuery] long count = 10000000, [FromQuery] int recordSize = 500)
        {
            // 1 month ≈ 2.59 million seconds (làm tròn thô)
            double secondsInMonth = 30.0 * 24.0 * 3600.0;
            
            // Ép kiểu double để tránh integer division bug trong C#
            var writeQps = (long)Math.Ceiling(count / secondsInMonth);
            var readQps = writeQps * 10; // Giả định tỷ lệ đọc:ghi là 10:1
            var peakQps = (writeQps + readQps) * 5; // Tải đỉnh gấp 5 lần trung bình

            // Tính toán dung lượng đĩa cứng
            double storagePerMonthGb = (count * recordSize) / (1024.0 * 1024.0 * 1024.0);
            double storageFor10YearsTb = (storagePerMonthGb * 12 * 10) / 1024.0;

            // Bộ luật quyết định động dựa trên số liệu ước lượng
            string dbRecommendation;
            if (peakQps > 5000 || storageFor10YearsTb > 10.0)
            {
                dbRecommendation = "MongoDB Sharded Cluster (NoSQL) with Hashed Shard Key + Redis Cache";
            }
            else
            {
                dbRecommendation = "PostgreSQL Primary-Replica (SQL) with Table Partitioning and Read/Write Split";
            }

            return Ok(new
            {
                step = "2. Back-of-the-envelope Estimation",
                inputs = new
                {
                    monthlyRecordVolume = count,
                    averageRecordSizeBytes = recordSize
                },
                estimations = new
                {
                    averageWriteQps = writeQps,
                    averageReadQps = readQps,
                    peakQps = peakQps,
                    storageNeededPerMonth = $"{storagePerMonthGb:F2} GB",
                    storageNeededFor10Years = $"{storageFor10YearsTb:F2} TB"
                },
                architectAdvice = new
                {
                    recommendedDatabase = dbRecommendation,
                    rationale = peakQps > 5000 
                        ? "High peak QPS and massive 10-year storage requirements exceed single SQL node capacity. Sharding NoSQL is required."
                        : "SQL scale fits within master-replica limit. Partitioning provides query pruning for timeline reads."
                }
            });
        }
    }
}
