using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SystemDesignDemo.Data;
using SystemDesignDemo.Models;

namespace SystemDesignDemo.Controllers
{
    [ApiController]
    [Route("api/indexing")]
    public class IndexingController : ControllerBase
    {
        private readonly WriteDbContext _context;

        public IndexingController(WriteDbContext context)
        {
            _context = context;
        }

        // GET /api/indexing/query/no-index: Ép quét toàn bảng (Seq Scan)
        [HttpGet("query/no-index")]
        public async Task<IActionResult> FindWithoutIndex([FromQuery] string category = "Electronics")
        {
            var sw = Stopwatch.StartNew();
            List<ProductEntity> rows;

            // Bắt đầu transaction để giữ cấu hình SET cục bộ trên connection
            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                await _context.Database.ExecuteSqlRawAsync("SET enable_indexscan = OFF");
                await _context.Database.ExecuteSqlRawAsync("SET enable_bitmapscan = OFF");

                rows = await _context.Products
                    .FromSqlRaw("SELECT * FROM products WHERE category = {0} ORDER BY price ASC", category)
                    .ToListAsync();

                // Trả lại cấu hình an toàn cho Connection Pool
                await _context.Database.ExecuteSqlRawAsync("SET enable_indexscan = ON");
                await _context.Database.ExecuteSqlRawAsync("SET enable_bitmapscan = ON");

                await transaction.CommitAsync();
            }

            sw.Stop();
            return Ok(new
            {
                scanType = "Sequential Scan (Forced)",
                executionTimeMs = Math.Round(sw.Elapsed.TotalMilliseconds, 3),
                count = rows.Count,
                data = rows.Take(10) // Chỉ trả về 10 phần tử làm ví dụ
            });
        }

        // GET /api/indexing/query/with-index: Cho phép planner dùng chỉ mục
        [HttpGet("query/with-index")]
        public async Task<IActionResult> FindWithIndex([FromQuery] string category = "Electronics", [FromQuery] decimal minPrice = 100)
        {
            var sw = Stopwatch.StartNew();

            var rows = await _context.Products
                .AsNoTracking()
                .Where(p => p.Category == category && p.Price >= minPrice)
                .OrderBy(p => p.Price)
                .ToListAsync();

            sw.Stop();
            return Ok(new
            {
                scanType = "Index Scan (Automatic)",
                executionTimeMs = Math.Round(sw.Elapsed.TotalMilliseconds, 3),
                count = rows.Count,
                data = rows.Take(10)
            });
        }

        // GET /api/indexing/explain: Đọc trực tiếp kế hoạch thực thi EXPLAIN ANALYZE
        [HttpGet("explain")]
        public async Task<IActionResult> GetExplain([FromQuery] string sql)
        {
            if (string.IsNullOrEmpty(sql))
            {
                sql = "SELECT * FROM products WHERE category = 'Electronics' ORDER BY price ASC";
            }

            var planLines = new List<string>();
            var conn = _context.Database.GetDbConnection();
            
            if (conn.State != ConnectionState.Open) 
                await conn.OpenAsync();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "EXPLAIN ANALYZE " + sql;
                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        planLines.Add(reader.GetString(0));
                    }
                }
            }

            var fullPlan = string.Join("\n", planLines);
            var match = Regex.Match(fullPlan, @"Execution Time:\s+([\d.]+)\s+ms");
            var executionTime = match.Success ? $"{match.Groups[1].Value} ms" : "N/A";

            return Ok(new
            {
                query = sql,
                executionTime = executionTime,
                plan = fullPlan
            });
        }

        // GET /api/indexing/stats: Xem kích thước index và tần suất sử dụng
        [HttpGet("stats")]
        public async Task<IActionResult> GetStats()
        {
            var tableStats = new Dictionary<string, object>();
            var indexStats = new List<object>();

            var conn = _context.Database.GetDbConnection();
            if (conn.State != ConnectionState.Open) 
                await conn.OpenAsync();

            // 1. Thống kê bảng
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT relname, seq_scan, idx_scan, n_live_tup FROM pg_stat_user_tables WHERE relname = 'products'";
                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    if (await reader.ReadAsync())
                    {
                        tableStats["tableName"] = reader.GetString(0);
                        tableStats["sequentialScansCount"] = reader.GetInt64(1);
                        tableStats["indexScansCount"] = reader.GetInt64(2);
                        tableStats["liveRowsCount"] = reader.GetInt64(3);
                    }
                }
            }

            // 2. Thống kê index
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT indexrelname, idx_scan, pg_size_pretty(pg_relation_size(indexrelid)) FROM pg_stat_user_indexes WHERE relname = 'products'";
                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        indexStats.Add(new
                        {
                            indexName = reader.GetString(0),
                            timesUsed = reader.GetInt64(1),
                            indexSize = reader.GetString(2)
                        });
                    }
                }
            }

            return Ok(new
            {
                table = tableStats,
                indexes = indexStats
            });
        }
    }
}
