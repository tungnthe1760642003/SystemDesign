using Microsoft.EntityFrameworkCore;
using SystemDesignDemo.Models;

namespace SystemDesignDemo.Data
{
    // WriteDbContext dùng cho các thao tác ghi (Write Node - Primary)
    public class WriteDbContext : DbContext
    {
        public WriteDbContext(DbContextOptions<WriteDbContext> options) : base(options) {}
        
        public DbSet<ProductEntity> Products => Set<ProductEntity>();
        public DbSet<OrderEntity> Orders => Set<OrderEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            DbContextHelper.ConfigureModel(modelBuilder);
        }
    }

    // ReadDbContext dùng cho các thao tác đọc (Read Node - Replica)
    public class ReadDbContext : DbContext
    {
        public ReadDbContext(DbContextOptions<ReadDbContext> options) : base(options) {}

        public DbSet<ProductEntity> Products => Set<ProductEntity>();
        public DbSet<OrderEntity> Orders => Set<OrderEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            DbContextHelper.ConfigureModel(modelBuilder);
        }
    }

    // Độc lập dùng chung cấu hình Schema
    internal static class DbContextHelper
    {
        public static void ConfigureModel(ModelBuilder modelBuilder)
        {
            // Cấu hình Composite Key cho bảng phân vùng 'orders' (id + created_at)
            modelBuilder.Entity<OrderEntity>(entity =>
            {
                entity.HasKey(o => new { o.Id, o.CreatedAt });
            });

            // Cấu hình B-Tree Indexes cho bảng 'products'
            modelBuilder.Entity<ProductEntity>(entity =>
            {
                entity.HasKey(p => p.Id);
                
                // Composite B-Tree index phục vụ range scan & sort
                entity.HasIndex(p => new { p.Category, p.Price }).HasDatabaseName("idx_category_price");
                
                // Single index
                entity.HasIndex(p => p.Brand).HasDatabaseName("idx_brand");
                
                // Unique index
                entity.HasIndex(p => p.Sku).HasDatabaseName("idx_sku").IsUnique();
            });
        }
    }
}
