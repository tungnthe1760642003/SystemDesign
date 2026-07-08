using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using MongoDB.Bson;
using MongoDB.Driver;
using SystemDesignDemo.Data;
using SystemDesignDemo.Models;

namespace SystemDesignDemo.Services
{
    public class BenchmarkService
    {
        private static readonly string[] Categories = {
            "Electronics", "Clothing", "Books", "Home", "Sports", "Toys", "Food", "Automotive"
        };

        private readonly WriteDbContext _sqlContext;
        private readonly IMongoCollection<ProductDocument> _mongoCollection;

        public BenchmarkService(WriteDbContext sqlContext, IMongoClient mongoClient)
        {
            _sqlContext = sqlContext;
            var database = mongoClient.GetDatabase("app");
            _mongoCollection = database.GetCollection<ProductDocument>("products");
        }

        // Chèn hàng loạt dữ liệu vào cả SQL và NoSQL để so sánh
        public async Task<object> SeedAsync(int count)
        {
            var rand = new Random();
            var dtos = new List<ProductEntity>(count);
            var docs = new List<ProductDocument>(count);

            for (int i = 0; i < count; i++)
            {
                var id = Guid.NewGuid();
                var name = $"Product-{i + 1}";
                var price = Math.Round(rand.NextDouble() * 500.0 + 1.0, 2);
                var category = Categories[rand.Next(Categories.Length)];
                var sku = $"SKU-{(i + 1):D6}";
                
                var metadataJson = new JsonObject
                {
                    ["sku"] = sku,
                    ["weight"] = Math.Round(rand.NextDouble() * 10.0, 2),
                    ["inStock"] = rand.NextDouble() > 0.2
                };

                // Model PostgreSQL
                dtos.Add(new ProductEntity
                {
                    Id = id,
                    Name = name,
                    Sku = sku,
                    Price = (decimal)price,
                    Category = category,
                    Brand = "Acme",
                    Description = "Consolidated benchmark product",
                    Stock = 100,
                    Rating = 4.5m,
                    Metadata = JsonDocument.Parse(metadataJson.ToJsonString()),
                    CreatedAt = DateTime.UtcNow
                });

                // Model MongoDB
                var bsonMeta = BsonDocument.Parse(metadataJson.ToJsonString());
                var dictMeta = new Dictionary<string, object>();
                foreach (var el in bsonMeta)
                {
                    dictMeta[el.Name] = BsonTypeMapper.MapToDotNetValue(el.Value);
                }

                docs.Add(new ProductDocument
                {
                    Name = name,
                    Sku = sku,
                    Price = price,
                    Category = category,
                    Brand = "Acme",
                    Description = "Consolidated benchmark product",
                    Stock = 100,
                    Rating = 4.5,
                    Metadata = dictMeta,
                    CreatedAt = DateTime.UtcNow
                });
            }

            // 1. Xóa dữ liệu cũ
            await _sqlContext.Products.ExecuteDeleteAsync();
            await _mongoCollection.DeleteManyAsync(new BsonDocument());

            // 2. Bulk Insert vào Postgres
            _sqlContext.ChangeTracker.AutoDetectChangesEnabled = false; // Tắt tracking để tăng tốc ghi
            _sqlContext.Products.AddRange(dtos);
            await _sqlContext.SaveChangesAsync();
            _sqlContext.ChangeTracker.AutoDetectChangesEnabled = true;

            // 3. Bulk Insert vào MongoDB
            if (docs.Count > 0)
            {
                await _mongoCollection.InsertManyAsync(docs, new InsertManyOptions { IsOrdered = false });
            }

            return new { seeded = count };
        }

        // Thực thi so sánh Query Latency
        public async Task<object> CompareAsync(string category)
        {
            var sw = new Stopwatch();

            // SQL Category Filter
            sw.Start();
            var sqlCatRes = await _sqlContext.Products
                .AsNoTracking()
                .Where(p => p.Category == category)
                .ToListAsync();
            sw.Stop();
            double sqlCatMs = sw.Elapsed.TotalMilliseconds;

            // NoSQL Category Filter
            sw.Reset();
            sw.Start();
            var nosqlCatRes = await _mongoCollection.Find(p => p.Category == category).ToListAsync();
            sw.Stop();
            double nosqlCatMs = sw.Elapsed.TotalMilliseconds;

            // SQL Search
            var keyword = "Product-1";
            sw.Reset();
            sw.Start();
            var sqlSearchRes = await _sqlContext.Products
                .AsNoTracking()
                .Where(p => EF.Functions.Like(p.Name, $"%{keyword}%"))
                .ToListAsync();
            sw.Stop();
            double sqlSearchMs = sw.Elapsed.TotalMilliseconds;

            // NoSQL Search
            sw.Reset();
            sw.Start();
            var filter = Builders<ProductDocument>.Filter.Regex(p => p.Name, new BsonRegularExpression(keyword, "i"));
            var nosqlSearchRes = await _mongoCollection.Find(filter).ToListAsync();
            sw.Stop();
            double nosqlSearchMs = sw.Elapsed.TotalMilliseconds;

            return new
            {
                findByCategory = new
                {
                    sqlMs = Math.Round(sqlCatMs, 2),
                    nosqlMs = Math.Round(nosqlCatMs, 2),
                    sqlCount = sqlCatRes.Count,
                    nosqlCount = nosqlCatRes.Count
                },
                search = new
                {
                    sqlMs = Math.Round(sqlSearchMs, 2),
                    nosqlMs = Math.Round(nosqlSearchMs, 2),
                    sqlCount = sqlSearchRes.Count,
                    nosqlCount = nosqlSearchRes.Count
                }
            };
        }
    }
}
