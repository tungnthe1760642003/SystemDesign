using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MongoDB.Bson;
using MongoDB.Driver;
using SystemDesignDemo.Models;

namespace SystemDesignDemo.Services
{
    public class UsersService
    {
        private static readonly string[] Countries = {
            "US", "UK", "DE", "FR", "JP", "KR", "IN", "BR", "AU", "CA",
            "SG", "VN", "TH", "ID", "MX", "ES", "IT", "NL", "SE", "PL"
        };
        private static readonly string[] Tiers = { "free", "pro", "enterprise" };

        private readonly IMongoClient _client;
        private readonly IMongoDatabase _database;
        private readonly IMongoCollection<UserEntity> _usersCollection;

        public UsersService(IMongoClient client)
        {
            _client = client;
            _database = client.GetDatabase("app");
            _usersCollection = _database.GetCollection<UserEntity>("users");
        }

        // Targeted point query: Tìm theo shard key userId
        public async Task<UserEntity?> FindByUserIdAsync(string userId)
        {
            var filter = Builders<UserEntity>.Filter.Eq(u => u.UserId, userId);
            return await _usersCollection.Find(filter).FirstOrDefaultAsync();
        }

        // Scatter-gather query: Lọc theo country (không phải shard key)
        public async Task<List<UserEntity>> FindByCountryAsync(string country)
        {
            var filter = Builders<UserEntity>.Filter.Eq(u => u.Country, country);
            return await _usersCollection.Find(filter).ToListAsync();
        }

        // Bulk insert seed
        public async Task<object> SeedAsync(int count)
        {
            var rand = new Random();
            var batchSize = 1000;
            var inserted = 0;

            for (int i = 0; i < count; i += batchSize)
            {
                int currentBatchSize = Math.Min(batchSize, count - i);
                var batch = new List<UserEntity>(currentBatchSize);

                for (int j = 0; j < currentBatchSize; j++)
                {
                    var suffix = Guid.NewGuid().ToString("n").Substring(0, 8);
                    batch.Add(new UserEntity
                    {
                        UserId = $"user-{suffix}-{i + j}",
                        Email = $"user.{suffix}@example.com",
                        Name = $"User {suffix}",
                        Country = Countries[rand.Next(Countries.Length)],
                        Tier = Tiers[rand.Next(Tiers.Length)],
                        LoginCount = rand.Next(500),
                        LastLoginAt = DateTime.UtcNow.AddDays(-rand.Next(30)),
                        CreatedAt = DateTime.UtcNow
                    });
                }

                // Ordered = false để MongoDB đẩy đồng thời ghi song song xuống các shard
                await _usersCollection.InsertManyAsync(batch, new InsertManyOptions { IsOrdered = false });
                inserted += currentBatchSize;
            }

            return new { inserted };
        }

        // Đo phân bố dữ liệu vật lý (collStats)
        public async Task<object> GetShardDistributionAsync()
        {
            var stats = await _database.RunCommandAsync<BsonDocument>(new BsonDocument("collStats", "users"));

            return new
            {
                ns = stats.GetValue("ns", "").ToString(),
                sharded = stats.GetValue("sharded", false).AsBoolean,
                count = stats.GetValue("count", 0L).ToInt64(),
                size = stats.GetValue("size", 0L).ToInt64(),
                nchunks = stats.GetValue("nchunks", 0).ToInt32(),
                shards = BsonTypeMapper.MapToDotNetValue(stats.GetValue("shards", new BsonDocument()))
            };
        }

        // Đọc danh sách Shards, Databases, Chunks trong cụm
        public async Task<object> GetShardStatusAsync()
        {
            var adminDb = _client.GetDatabase("admin");
            var shardsDoc = await adminDb.RunCommandAsync<BsonDocument>(new BsonDocument("listShards", 1));
            var databasesDoc = await adminDb.RunCommandAsync<BsonDocument>(new BsonDocument("listDatabases", 1));

            var configDb = _client.GetDatabase("config");
            var chunksCursor = await configDb.GetCollection<BsonDocument>("chunks").FindAsync(new BsonDocument("ns", "app.users"));
            var chunksList = await chunksCursor.ToListAsync();

            var collectionsCursor = await configDb.GetCollection<BsonDocument>("collections").FindAsync(new BsonDocument());
            var colList = await collectionsCursor.ToListAsync();

            var chunks = chunksList.Select(c => new
            {
                shard = c.GetValue("shard", "").ToString(),
                min = BsonTypeMapper.MapToDotNetValue(c.GetValue("min")),
                max = BsonTypeMapper.MapToDotNetValue(c.GetValue("max"))
            }).ToList();

            var shardedCollections = colList.Select(c => new
            {
                ns = c.GetValue("_id", "").ToString(),
                key = BsonTypeMapper.MapToDotNetValue(c.GetValue("key")),
                unique = c.GetValue("unique", false).AsBoolean
            }).ToList();

            return new
            {
                shards = BsonTypeMapper.MapToDotNetValue(shardsDoc.GetValue("shards", new BsonArray())),
                databases = BsonTypeMapper.MapToDotNetValue(databasesDoc.GetValue("databases", new BsonArray())),
                chunks,
                shardedCollections
            };
        }

        // Chạy explain plan cho query
        public async Task<object> ExplainQueryAsync(string field, string value)
        {
            var query = new BsonDocument
            {
                { "find", "users" },
                { "filter", new BsonDocument(field, value) }
            };
            var explainCmd = new BsonDocument
            {
                { "explain", query },
                { "verbosity", "executionStats" }
            };
            var explanation = await _database.RunCommandAsync<BsonDocument>(explainCmd);
            return BsonTypeMapper.MapToDotNetValue(explanation);
        }
    }
}
