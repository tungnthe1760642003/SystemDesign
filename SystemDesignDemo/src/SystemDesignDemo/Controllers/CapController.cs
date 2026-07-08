using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using SystemDesignDemo.Services;

namespace SystemDesignDemo.Controllers
{
    [ApiController]
    [Route("api/cap")]
    public class CapController : ControllerBase
    {
        private readonly CapNodeService _capService;

        public CapController(CapNodeService capService)
        {
            _capService = capService;
        }

        // POST /api/cap/transfer: Chuyển/nhận tiền trên node này
        [HttpPost("transfer")]
        public async Task<IActionResult> Transfer([FromQuery] long amount)
        {
            try
            {
                var newBalance = await _capService.TransferAsync(amount);
                return Ok(new
                {
                    message = "Transfer committed successfully",
                    node = _capService.NodeName,
                    mode = _capService.Mode,
                    amount = amount,
                    currentBalance = newBalance
                });
            }
            catch (System.Exception ex)
            {
                // CP Mode: Trả về 503 Service Unavailable khi rớt mạng ngang hàng
                return StatusCode(503, new
                {
                    message = "Transaction aborted (CP Consistency Violation)",
                    node = _capService.NodeName,
                    error = ex.Message
                });
            }
        }

        // GET /api/cap/balance: Xem số dư hiện tại trên node này
        [HttpGet("balance")]
        public IActionResult GetBalance()
        {
            return Ok(new
            {
                node = _capService.NodeName,
                balance = _capService.Balance,
                mode = _capService.Mode
            });
        }

        // POST /api/cap/mode: Cấu hình chế độ CP hoặc AP
        [HttpPost("mode")]
        public IActionResult SetMode([FromQuery] string value)
        {
            _capService.SetMode(value);
            return Ok(new
            {
                node = _capService.NodeName,
                mode = _capService.Mode
            });
        }

        // GET /api/cap/status: Xem thông tin tổng quan bao gồm outbox
        [HttpGet("status")]
        public IActionResult GetStatus()
        {
            return Ok(new
            {
                node = _capService.NodeName,
                peers = _capService.Peers,
                mode = _capService.Mode,
                balance = _capService.Balance,
                outboxCount = _capService.Outbox.Count,
                outbox = _capService.Outbox,
                history = _capService.History
            });
        }

        // POST /api/cap/reconcile: Trực tiếp chạy đồng bộ bù (Anti-entropy)
        [HttpPost("reconcile")]
        public async Task<IActionResult> Reconcile()
        {
            await _capService.TriggerReconciliationAsync();
            return Ok(new
            {
                message = "Anti-entropy loop completed",
                node = _capService.NodeName,
                remainingOutbox = _capService.Outbox.Count
            });
        }

        // POST /api/cap/internal/sync: API nội bộ phục vụ cho các Node ngang hàng gọi
        [HttpPost("internal/sync")]
        public IActionResult InternalSync([FromQuery] long amount)
        {
            _capService.ReceiveSync(amount);
            return Ok(new { message = "Sync received" });
        }
    }
}
