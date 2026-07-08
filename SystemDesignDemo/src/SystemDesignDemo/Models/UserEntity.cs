using System;
using System.Text.Json.Serialization;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace SystemDesignDemo.Models
{
    // Mô hình cho Sharded Collection của MongoDB
    public class UserEntity
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        [JsonIgnore]
        public string? Id { get; set; }

        // Shard key - Mongo băm userId để phân tán chunk
        [BsonElement("userId")]
        [JsonPropertyName("userId")]
        public string UserId { get; set; } = null!;

        [BsonElement("email")]
        [JsonPropertyName("email")]
        public string Email { get; set; } = null!;

        [BsonElement("name")]
        [JsonPropertyName("name")]
        public string Name { get; set; } = null!;

        [BsonElement("country")]
        [JsonPropertyName("country")]
        public string Country { get; set; } = null!;

        [BsonElement("tier")]
        [JsonPropertyName("tier")]
        public string Tier { get; set; } = "free";

        [BsonElement("loginCount")]
        [JsonPropertyName("loginCount")]
        public int LoginCount { get; set; }

        [BsonElement("lastLoginAt")]
        [JsonPropertyName("lastLoginAt")]
        [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
        public DateTime LastLoginAt { get; set; }

        [BsonElement("createdAt")]
        [JsonPropertyName("createdAt")]
        [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
