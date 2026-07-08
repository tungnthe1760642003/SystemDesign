using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using SystemDesignDemo.Services;

namespace SystemDesignDemo.Controllers
{
    [ApiController]
    [Route("api/compare")]
    public class CompareController : ControllerBase
    {
        private readonly BenchmarkService _benchmarkService;

        public CompareController(BenchmarkService benchmarkService)
        {
            _benchmarkService = benchmarkService;
        }

        // POST /api/compare/seed: Ghi dữ liệu đồng bộ vào cả 2 database engine
        [HttpPost("seed")]
        public async Task<IActionResult> Seed([FromQuery] int count = 1000)
        {
            var result = await _benchmarkService.SeedAsync(count);
            return StatusCode(201, result);
        }

        // GET /api/compare: So sánh hiệu năng thực tế của SQL và NoSQL
        [HttpGet]
        public async Task<IActionResult> Compare([FromQuery] string category = "Electronics")
        {
            var result = await _benchmarkService.CompareAsync(category);
            return Ok(result);
        }
    }
}
