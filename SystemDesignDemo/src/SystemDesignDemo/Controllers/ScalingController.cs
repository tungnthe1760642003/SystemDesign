using System;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;

namespace SystemDesignDemo.Controllers
{
    [ApiController]
    [Route("api/scaling")]
    public class ScalingController : ControllerBase
    {
        private readonly IDistributedCache _cache;

        public ScalingController(IDistributedCache cache)
        {
            _cache = cache;
        }

        // POST /api/scaling/session: Lưu thông tin session vào Redis chung
        [HttpPost("session")]
        public async Task<IActionResult> SetSession([FromQuery] string key, [FromQuery] string value)
        {
            var options = new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10)
            };
            
            await _cache.SetStringAsync($"session:{key}", value, options);
            
            return Ok(new
            {
                message = "Session saved to Redis",
                node = Environment.GetEnvironmentVariable("NODE_NAME") ?? "Node-A",
                key = key,
                value = value
            });
        }

        // GET /api/scaling/session: Lấy thông tin session từ Redis (có thể gọi chéo qua Load Balancer)
        [HttpGet("session")]
        public async Task<IActionResult> GetSession([FromQuery] string key)
        {
            var value = await _cache.GetStringAsync($"session:{key}");
            
            return Ok(new
            {
                node = Environment.GetEnvironmentVariable("NODE_NAME") ?? "Node-A",
                key = key,
                value = value ?? "(Session Expired or Not Found)"
            });
        }

        // GET /api/scaling/cpu-load: Tạo tải CPU cao để kiểm chứng giới hạn CGroup (cpus: 0.5) của Docker
        [HttpGet("cpu-load")]
        public IActionResult TriggerCpuLoad([FromQuery] int iterations = 1000000)
        {
            var sw = Stopwatch.StartNew();
            
            // Giả lập phép tính CPU-bound nặng: Tính số nguyên tố liên tục
            long count = 0;
            for (int i = 2; i < iterations; i++)
            {
                bool isPrime = true;
                for (int j = 2; j <= Math.Sqrt(i); j++)
                {
                    if (i % j == 0)
                    {
                        isPrime = false;
                        break;
                    }
                }
                if (isPrime) count++;
            }

            sw.Stop();
            return Ok(new
            {
                node = Environment.GetEnvironmentVariable("NODE_NAME") ?? "Node-A",
                iterations = iterations,
                primesCount = count,
                elapsedMs = sw.ElapsedMilliseconds,
                message = "CPU-bound task completed"
            });
        }
    }
}
