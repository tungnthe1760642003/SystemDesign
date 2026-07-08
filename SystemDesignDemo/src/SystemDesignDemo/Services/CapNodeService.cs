using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Polly;
using SystemDesignDemo.Models;

namespace SystemDesignDemo.Services
{
    public class CapNodeService
    {
        private readonly HttpClient _http;
        private readonly ILogger<CapNodeService> _logger;
        private readonly string _nodeName;
        private readonly string[] _peers;
        
        // Trạng thái số dư trong bộ nhớ (Thread-safe)
        private static long _balance = 1000;
        private static readonly object _lock = new();

        // Chế độ mặc định (CP hoặc AP)
        private static string _mode = "CP";

        // Hàng đợi giao dịch chưa gửi thành công (Outbox cho AP mode)
        private static readonly ConcurrentQueue<TransactionRecord> _outbox = new();
        private static readonly List<TransactionRecord> _history = new();

        public CapNodeService(IHttpClientFactory httpFactory, IConfiguration config, ILogger<CapNodeService> logger)
        {
            _logger = logger;
            _nodeName = Environment.GetEnvironmentVariable("NODE_NAME") ?? "Node-A";
            
            // Đọc danh sách các node khác trong cụm
            var peersEnv = Environment.GetEnvironmentVariable("PEERS") ?? "";
            _peers = peersEnv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            
            // Khởi tạo client kết nối peers, cài timeout ngắn (2 giây) để giả lập rớt mạng nhanh
            _http = httpFactory.CreateClient();
            _http.Timeout = TimeSpan.FromSeconds(2);
        }

        public string NodeName => _nodeName;
        public string[] Peers => _peers;
        public string Mode => _mode;
        public long Balance => _balance;
        public List<TransactionRecord> History => _history;
        public List<TransactionRecord> Outbox => _outbox.ToList();

        public void SetMode(string mode)
        {
            if (mode.ToUpper() == "CP" || mode.ToUpper() == "AP")
            {
                _mode = mode.ToUpper();
                _logger.LogInformation("Node {Node} switched consistency mode to {Mode}", _nodeName, _mode);
            }
        }

        // Điểm lõi: Giao dịch CAP
        public async Task<long> TransferAsync(long amount)
        {
            if (_mode == "CP")
            {
                _logger.LogInformation("[CP Mode] Initiating transfer of {Amount} on {Node}", amount, _nodeName);
                
                // CHẾ ĐỘ CP: Phải đồng bộ số dư sang tất cả các Node ngang hàng trước.
                // Nếu một trong các node bị rớt mạng, giao dịch toàn cục bị huỷ bỏ (Rollback).
                await SyncToPeersAsync(amount);
                
                lock (_lock)
                {
                    _balance += amount;
                    AddHistoryRecord(amount, true);
                }
                
                _logger.LogInformation("[CP Mode] Transfer committed globally. Balance = {Balance}", _balance);
                return _balance;
            }
            else
            {
                _logger.LogInformation("[AP Mode] Initiating local transfer of {Amount} on {Node}", amount, _nodeName);
                
                // CHẾ ĐỘ AP: Ghi nhận cục bộ ngay lập tức để giữ tính sẵn sàng (Availability).
                long localBal;
                var record = AddHistoryRecord(amount, false);
                
                lock (_lock)
                {
                    _balance += amount;
                    localBal = _balance;
                }

                // Đẩy tác vụ đồng bộ ngầm (Fire-and-Forget) với cơ chế tự động thử lại (Polly)
                _outbox.Enqueue(record);
                _ = Task.Run(async () => await ProcessOutboxAsync());

                _logger.LogInformation("[AP Mode] Transfer committed locally. Balance = {Balance}", localBal);
                return localBal;
            }
        }

        // Nhận lệnh đồng bộ số dư từ node khác gửi tới
        public void ReceiveSync(long amount)
        {
            lock (_lock)
            {
                _balance += amount;
                _logger.LogInformation("Node {Node} received sync: {Amount}. New Balance = {Balance}", _nodeName, amount, _balance);
            }
        }

        // Gọi API đồng bộ sang các peer
        private async Task SyncToPeersAsync(long amount)
        {
            var tasks = new List<Task>();
            foreach (var peer in _peers)
            {
                tasks.Add(SendSyncToPeerWithExceptionAsync(peer, amount));
            }
            // Đợi tất cả hoàn thành. Nếu có bất kỳ node nào báo lỗi (hoặc timeout), ném Exception
            await Task.WhenAll(tasks);
        }

        private async Task SendSyncToPeerWithExceptionAsync(string peer, long amount)
        {
            var url = $"http://{peer}/api/cap/internal/sync?amount={amount}";
            _logger.LogInformation("Sending sync to peer {Peer}: {Url}", peer, url);
            
            var response = await _http.PostAsync(url, null);
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException($"Failed to sync with peer {peer}. Status: {response.StatusCode}");
            }
        }

        // Xử lý Outbox bất đồng bộ (Anti-Entropy cho AP)
        private async Task ProcessOutboxAsync()
        {
            // Thiết lập retry policy của Polly: thử lại 3 lần, giãn cách tăng dần
            var retryPolicy = Policy
                .Handle<Exception>()
                .WaitAndRetryAsync(3, retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
                    (exception, timeSpan, context) =>
                    {
                        _logger.LogWarning("Sync failed. Retrying in {Delay}s. Error: {Msg}", timeSpan.TotalSeconds, exception.Message);
                    });

            while (_outbox.TryPeek(out var record))
            {
                bool success = true;
                foreach (var peer in _peers)
                {
                    try
                    {
                        await retryPolicy.ExecuteAsync(async () =>
                        {
                            var url = $"http://{peer}/api/cap/internal/sync?amount={record.Amount}";
                            var res = await _http.PostAsync(url, null);
                            res.EnsureSuccessStatusCode();
                        });
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError("Anti-Entropy sync failed permanently for peer {Peer} due to: {Msg}", peer, ex.Message);
                        success = false;
                    }
                }

                if (success)
                {
                    _outbox.TryDequeue(out var dequeued);
                    if (dequeued != null)
                    {
                        lock (_lock)
                        {
                            var hist = _history.Find(h => h.Id == dequeued.Id);
                            if (hist != null) hist.IsSynced = true;
                        }
                    }
                }
                else
                {
                    // Nếu rớt mạng hoàn toàn, tạm thời dừng luồng xử lý và đợi vòng quét tiếp theo
                    break;
                }
            }
        }

        // Đồng bộ bù thủ công (Anti-Entropy triggering)
        public async Task TriggerReconciliationAsync()
        {
            _logger.LogInformation("Triggering manual anti-entropy reconciliation loop...");
            await ProcessOutboxAsync();
        }

        private TransactionRecord AddHistoryRecord(long amount, bool isSynced)
        {
            var record = new TransactionRecord
            {
                Id = Guid.NewGuid(),
                SourceNode = _nodeName,
                TargetNode = string.Join(",", _peers),
                Amount = amount,
                Mode = _mode,
                IsSynced = isSynced,
                Timestamp = DateTime.UtcNow
            };
            lock (_lock)
            {
                _history.Add(record);
            }
            return record;
        }
    }
}
