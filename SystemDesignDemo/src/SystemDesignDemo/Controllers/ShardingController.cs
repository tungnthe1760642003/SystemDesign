using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using SystemDesignDemo.Services;

namespace SystemDesignDemo.Controllers
{
    [ApiController]
    [Route("api/sharding")]
    public class ShardingController : ControllerBase
    {
        private readonly UsersService _usersService;

        public ShardingController(UsersService usersService)
        {
            _usersService = usersService;
        }

        // POST /api/sharding/seed: Ghi lượng lớn user rải đều qua cluster
        [HttpPost("seed")]
        public async Task<IActionResult> Seed([FromQuery] int count = 10000)
        {
            var result = await _usersService.SeedAsync(count);
            return StatusCode(201, result);
        }

        // GET /api/sharding/users/:userId: Targeted point query theo Shard Key (userId)
        [HttpGet("users/{userId}")]
        public async Task<IActionResult> GetByUserId([FromRoute] string userId)
        {
            var user = await _usersService.FindByUserIdAsync(userId);
            if (user == null) return NotFound(new { message = "User not found" });
            
            return Ok(new
            {
                queryType = "Targeted Query (SINGLE_SHARD)",
                data = user
            });
        }

        // GET /api/sharding/users/country/:country: Scatter-Gather query theo field thường
        [HttpGet("users/country/{country}")]
        public async Task<IActionResult> GetByCountry([FromRoute] string country)
        {
            var users = await _usersService.FindByCountryAsync(country);
            return Ok(new
            {
                queryType = "Scatter-Gather Query (SHARD_MERGE / Fan-out)",
                count = users.Count,
                data = users
            });
        }

        // GET /api/sharding/explain: Đọc winningPlan từ MongoDB explain
        [HttpGet("explain")]
        public async Task<IActionResult> Explain([FromQuery] string field, [FromQuery] string value)
        {
            if (string.IsNullOrEmpty(field)) field = "userId";
            if (string.IsNullOrEmpty(value)) value = "user-1234";

            var explanation = await _usersService.ExplainQueryAsync(field, value);
            return Ok(explanation);
        }

        // GET /api/sharding/distribution: Xem stats phân bổ chunk vật lý của users collection
        [HttpGet("distribution")]
        public async Task<IActionResult> GetDistribution()
        {
            var distribution = await _usersService.GetShardDistributionAsync();
            return Ok(distribution);
        }

        // GET /api/sharding/status: Xem tổng quan cấu trúc cluster (shards list & chunks)
        [HttpGet("status")]
        public async Task<IActionResult> GetStatus()
        {
            var status = await _usersService.GetShardStatusAsync();
            return Ok(status);
        }
    }
}
