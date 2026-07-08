using System;
using System.Collections.Generic;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace SystemDesignDemo.Models
{
    // Mô hình tài liệu cho MongoDB
    public class ProductDocument
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        [System.Text.Json.Serialization.JsonPropertyName("_id")]
        public string? Id { get; set; }

        [BsonElement("name")]
        public string Name { get; set; } = null!;

        [BsonElement("sku")]
        public string Sku { get; set; } = null!;

        [BsonElement("price")]
        public double Price { get; set; }

        [BsonElement("category")]
        public string Category { get; set; } = null!;

        [BsonElement("brand")]
        public string? Brand { get; set; }

        [BsonElement("description")]
        public string? Description { get; set; }

        [BsonElement("stock")]
        public int Stock { get; set; }

        [BsonElement("rating")]
        public double Rating { get; set; }

        // Metadata is represented as a dynamic dictionary in MongoDB
        [BsonElement("metadata")]
        public Dictionary<string, object>? Metadata { get; set; }

        [BsonElement("createdAt")]
        [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
