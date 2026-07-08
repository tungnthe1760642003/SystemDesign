using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;
using Npgsql;
using SystemDesignDemo.Data;
using SystemDesignDemo.Models;
using SystemDesignDemo.Services;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// 1. Cấu hình cổng Kestrel dựa trên biến môi trường PORT (mặc định 3000)
if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    var port = Environment.GetEnvironmentVariable("PORT") ?? "3000";
    builder.WebHost.UseUrls($"http://*:{port}");
}

// 2. Cấu hình định dạng JSON tuần tự
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    });

// 3. Nạp và Cấu hình PostgreSQL (Write Node - Primary)
var pgDb = Environment.GetEnvironmentVariable("POSTGRES_DB") ?? "orders_db";
var pgUser = Environment.GetEnvironmentVariable("POSTGRES_USER") ?? "postgres";
var pgPass = Environment.GetEnvironmentVariable("POSTGRES_PASSWORD") ?? "Cuong123_A";

var pgMasterHost = Environment.GetEnvironmentVariable("POSTGRES_HOST") ?? "localhost";
var pgMasterPort = Environment.GetEnvironmentVariable("POSTGRES_PORT") ?? "5432";
var pgMasterConnString = $"Host={pgMasterHost};Port={pgMasterPort};Database={pgDb};Username={pgUser};Password={pgPass};Include Error Detail=true";

// Ánh xạ enum orders_status_enum cho Master
var masterDsBuilder = new NpgsqlDataSourceBuilder(pgMasterConnString);
masterDsBuilder.MapEnum<OrderStatus>("orders_status_enum");
var masterDataSource = masterDsBuilder.Build();

builder.Services.AddDbContext<WriteDbContext>(options =>
    options.UseNpgsql(masterDataSource));

// 4. Nạp và Cấu hình PostgreSQL (Read Node - Replica)
var pgReplicaHost = Environment.GetEnvironmentVariable("POSTGRES_REPLICA_HOST") ?? "localhost";
var pgReplicaPort = Environment.GetEnvironmentVariable("POSTGRES_REPLICA_PORT") ?? "5433";
var pgReplicaConnString = $"Host={pgReplicaHost};Port={pgReplicaPort};Database={pgDb};Username={pgUser};Password={pgPass};Include Error Detail=true";

// Ánh xạ enum orders_status_enum cho Replica
var replicaDsBuilder = new NpgsqlDataSourceBuilder(pgReplicaConnString);
replicaDsBuilder.MapEnum<OrderStatus>("orders_status_enum");
var replicaDataSource = replicaDsBuilder.Build();

builder.Services.AddDbContext<ReadDbContext>(options =>
    options.UseNpgsql(replicaDataSource));

// 5. Cấu hình MongoDB (IMongoClient - Singleton)
var mongoUri = Environment.GetEnvironmentVariable("MONGO_URI") ?? "mongodb://localhost:27017";
builder.Services.AddSingleton<IMongoClient>(new MongoClient(mongoUri));

// 6. Cấu hình Redis Cache (Distributed Cache)
var redisConn = Environment.GetEnvironmentVariable("REDIS_CONNECTION") ?? "localhost:6379";
builder.Services.AddStackExchangeRedisCache(options =>
    options.Configuration = redisConn);

// 7. Cấu hình HttpClientFactory để giao tiếp ngang hàng (CAP Peer-to-Peer sync)
builder.Services.AddHttpClient();

// 8. Đăng ký các dịch vụ nghiệp vụ
builder.Services.AddScoped<CapNodeService>();
builder.Services.AddScoped<BenchmarkService>();
builder.Services.AddScoped<UsersService>();

var app = builder.Build();

// Tự động kiểm tra và khởi tạo cơ sở dữ liệu Postgres Master lúc khởi động
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<WriteDbContext>();
    // Đợi 5 giây phòng trường hợp database Postgres chưa kịp nhận kết nối
    int retryCount = 0;
    while (retryCount < 5)
    {
        try
        {
            context.Database.EnsureCreated();
            break;
        }
        catch (Exception ex)
        {
            retryCount++;
            Console.WriteLine($"Waiting for PostgreSQL primary to be ready... Attempt {retryCount}/5. Error: {ex.Message}");
            Thread.Sleep(3000);
        }
    }
}

app.MapControllers();
app.Run();
