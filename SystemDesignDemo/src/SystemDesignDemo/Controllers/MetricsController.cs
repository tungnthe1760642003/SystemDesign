using System;
using System.Diagnostics;
using System.Threading;
using Microsoft.AspNetCore.Mvc;

namespace SystemDesignDemo.Controllers
{
    [ApiController]
    [Route("api/metrics")]
    public class MetricsController : ControllerBase
    {
        private static int _activeRequests = 0;

        [HttpGet]
        public IActionResult GetMetrics()
        {
            // Tăng số request đang xử lý đồng thời (Thread-safe)
            Interlocked.Increment(ref _activeRequests);
            try
            {
                // Đo dung lượng RAM đang cấp phát bởi Garbage Collector
                long gcMemory = GC.GetTotalMemory(forceFullCollection: false);
                
                // Lấy thông số luồng từ ThreadPool
                ThreadPool.GetAvailableThreads(out int workerThreads, out int completionPortThreads);
                ThreadPool.GetMaxThreads(out int maxWorkerThreads, out int maxCompletionPortThreads);

                return Ok(new
                {
                    nodeName = Environment.GetEnvironmentVariable("NODE_NAME") ?? "Localhost",
                    machineName = Environment.MachineName,
                    activeRequests = _activeRequests,
                    gcAllocatedMemoryBytes = gcMemory,
                    gcAllocatedMemoryMb = Math.Round(gcMemory / (1024.0 * 1024.0), 2),
                    threadPool = new
                    {
                        busyWorkerThreads = maxWorkerThreads - workerThreads,
                        busyCompletionPortThreads = maxCompletionPortThreads - completionPortThreads,
                        availableWorkerThreads = workerThreads
                    },
                    timestamp = DateTime.UtcNow
                });
            }
            finally
            {
                Interlocked.Decrement(ref _activeRequests);
            }
        }
    }
}
