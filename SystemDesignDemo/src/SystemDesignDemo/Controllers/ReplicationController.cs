using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SystemDesignDemo.Data;
using SystemDesignDemo.Models;

namespace SystemDesignDemo.Controllers
{
    [ApiController]
    [Route("api/replication")]
    public class ReplicationController : ControllerBase
    {
        private readonly WriteDbContext _writeContext;
        private readonly ReadDbContext _readContext;

        public ReplicationController(WriteDbContext writeContext, ReadDbContext readContext)
        {
            _writeContext = writeContext;
            _readContext = readContext;
        }

        // POST /api/replication/orders: Ghi đơn hàng vào PRIMARY (WriteDbContext)
        [HttpPost("orders")]
        public async Task<IActionResult> CreateOrder([FromBody] OrderEntity order)
        {
            order.Id = Guid.NewGuid();
            if (order.CreatedAt == default)
            {
                order.CreatedAt = DateTime.UtcNow;
            }

            _writeContext.Orders.Add(order);
            await _writeContext.SaveChangesAsync();

            return CreatedAtAction(nameof(GetOrders), new { id = order.Id }, new
            {
                message = "Order recorded on Primary",
                node = Environment.GetEnvironmentVariable("NODE_NAME") ?? "Node-A",
                data = order
            });
        }

        // GET /api/replication/orders: Đọc danh sách đơn hàng từ REPLICA (ReadDbContext)
        [HttpGet("orders")]
        public async Task<IActionResult> GetOrders()
        {
            var orders = await _readContext.Orders
                .AsNoTracking()
                .OrderByDescending(o => o.CreatedAt)
                .Take(100)
                .ToListAsync();

            return Ok(new
            {
                source = "Read from PostgreSQL Replica",
                node = Environment.GetEnvironmentVariable("NODE_NAME") ?? "Node-A",
                count = orders.Count,
                data = orders
            });
        }

        // POST /api/replication/seed: Ghi lượng lớn đơn hàng rải đều các quý năm 2024
        [HttpPost("seed")]
        public async Task<IActionResult> SeedOrders([FromQuery] int count = 1000)
        {
            var rand = new Random();
            var products = new[] { "Laptop", "Phone", "Tablet", "Monitor", "Keyboard", "Mouse" };
            var regions = new[] { "us-east", "us-west", "eu-west", "eu-east", "ap-southeast" };
            var statuses = new[] { OrderStatus.pending, OrderStatus.completed, OrderStatus.cancelled };

            var orders = new List<OrderEntity>(count);
            for (int i = 0; i < count; i++)
            {
                // Rải đều 12 tháng của năm 2024 để chèn đúng các Partition Q1->Q4
                int month = (i % 12) + 1;
                int day = (i % 28) + 1;

                orders.Add(new OrderEntity
                {
                    Id = Guid.NewGuid(),
                    CustomerId = $"cust-{(i + 1):D4}",
                    Product = products[i % products.Length],
                    Amount = (decimal)Math.Round(rand.NextDouble() * 2000.0 + 10.0, 2),
                    Region = regions[i % regions.Length],
                    Status = statuses[i % statuses.Length],
                    CreatedAt = new DateTime(2024, month, day, 12, 0, 0, DateTimeKind.Utc)
                });
            }

            _writeContext.ChangeTracker.AutoDetectChangesEnabled = false;
            _writeContext.Orders.AddRange(orders);
            await _writeContext.SaveChangesAsync();
            _writeContext.ChangeTracker.AutoDetectChangesEnabled = true;

            return Ok(new { inserted = count, message = "Seed orders distributed across 2024 quarters" });
        }

        // GET /api/replication/status: Đo replication lag qua LSN (Chỉ có ở Primary)
        [HttpGet("status")]
        public async Task<IActionResult> GetReplicationStatus()
        {
            var result = new List<Dictionary<string, object>>();
            var conn = _writeContext.Database.GetDbConnection();
            
            if (conn.State != ConnectionState.Open) 
                await conn.OpenAsync();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
                    SELECT 
                        client_addr::text, 
                        state, 
                        sent_lsn::text, 
                        replay_lsn::text, 
                        cast(pg_wal_lsn_diff(sent_lsn, replay_lsn) as text) AS replication_lag_bytes, 
                        sync_state 
                    FROM pg_stat_replication";

                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        result.Add(new Dictionary<string, object>
                        {
                            ["clientAddress"] = reader.IsDBNull(0) ? "" : reader.GetString(0),
                            ["state"] = reader.IsDBNull(1) ? "" : reader.GetString(1),
                            ["sentLsn"] = reader.IsDBNull(2) ? "" : reader.GetString(2),
                            ["replayLsn"] = reader.IsDBNull(3) ? "" : reader.GetString(3),
                            ["lagBytes"] = reader.IsDBNull(4) ? "0" : reader.GetString(4),
                            ["syncState"] = reader.IsDBNull(5) ? "" : reader.GetString(5)
                        });
                    }
                }
            }

            return Ok(new
            {
                node = Environment.GetEnvironmentVariable("NODE_NAME") ?? "Node-A",
                activeReplications = result
            });
        }

        // GET /api/replication/partitions: Liệt kê danh sách các phân vùng thực tế của Postgres
        [HttpGet("partitions")]
        public async Task<IActionResult> GetPartitions()
        {
            var result = new List<Dictionary<string, object>>();
            var conn = _writeContext.Database.GetDbConnection();
            
            if (conn.State != ConnectionState.Open) 
                await conn.OpenAsync();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
                    SELECT 
                        parent.relname AS parent_table, 
                        child.relname AS partition_name, 
                        pg_get_expr(child.relpartbound, child.oid) AS partition_expression, 
                        pg_size_pretty(pg_relation_size(child.oid)) AS partition_size 
                    FROM pg_inherits 
                    JOIN pg_class parent ON pg_inherits.inhparent = parent.oid 
                    JOIN pg_class child ON pg_inherits.inhrelid = child.oid 
                    WHERE parent.relname = 'orders' 
                    ORDER BY child.relname";

                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        result.Add(new Dictionary<string, object>
                        {
                            ["parentTable"] = reader.GetString(0),
                            ["partitionName"] = reader.GetString(1),
                            ["rangeExpression"] = reader.GetString(2),
                            ["size"] = reader.GetString(3)
                        });
                    }
                }
            }

            return Ok(result);
        }
    }
}
