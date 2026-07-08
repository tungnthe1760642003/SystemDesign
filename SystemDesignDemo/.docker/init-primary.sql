-- ============================================================================
-- SCRIPT KHỞI TẠO POSTGRESQL PRIMARY (MASTER)
-- ============================================================================

-- 1. Tạo kiểu dữ liệu Enum cho trạng thái đơn hàng (nếu chưa tồn tại)
DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM pg_type WHERE typname = 'orders_status_enum') THEN
    CREATE TYPE orders_status_enum AS ENUM ('pending', 'completed', 'cancelled');
  END IF;
END
$$;

-- 2. Tạo bảng cha 'orders' phân vùng (Partitioned Table) theo dải ngày (RANGE on created_at)
-- PRIMARY KEY bắt buộc phải chứa cả cột khóa phân vùng (created_at)
CREATE TABLE IF NOT EXISTS orders (
  id            UUID DEFAULT gen_random_uuid(),
  customer_id   VARCHAR(255) NOT NULL,
  product       VARCHAR(255) NOT NULL,
  amount        DECIMAL(10,2) NOT NULL,
  region        VARCHAR(100) NOT NULL,
  status        orders_status_enum NOT NULL DEFAULT 'pending',
  created_at    TIMESTAMP NOT NULL DEFAULT NOW(),
  PRIMARY KEY (id, created_at)
) PARTITION BY RANGE (created_at);

-- 3. Tạo các phân vùng vật lý (Physical Partitions) cho năm 2024 theo từng Quý
CREATE TABLE IF NOT EXISTS orders_2024_q1 PARTITION OF orders
  FOR VALUES FROM ('2024-01-01') TO ('2024-04-01');

CREATE TABLE IF NOT EXISTS orders_2024_q2 PARTITION OF orders
  FOR VALUES FROM ('2024-04-01') TO ('2024-07-01');

CREATE TABLE IF NOT EXISTS orders_2024_q3 PARTITION OF orders
  FOR VALUES FROM ('2024-07-01') TO ('2024-10-01');

CREATE TABLE IF NOT EXISTS orders_2024_q4 PARTITION OF orders
  FOR VALUES FROM ('2024-10-01') TO ('2025-01-01');

-- 4. Tạo phân vùng mặc định (Default Partition) để hứng dữ liệu ngoài năm 2024
CREATE TABLE IF NOT EXISTS orders_default PARTITION OF orders DEFAULT;

-- 5. Đánh index trên cột 'region' để phục vụ việc tối ưu tìm kiếm theo vùng
CREATE INDEX IF NOT EXISTS idx_orders_region ON orders (region);

-- 6. Tạo tài khoản replicator có quyền REPLICATION phục vụ đồng bộ Streaming WAL sang Replica
DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'replicator') THEN
    CREATE ROLE replicator WITH REPLICATION LOGIN PASSWORD 'replicator_pass';
  END IF;
END
$$;

-- 7. Tạo Publication cho việc đồng bộ dữ liệu (Logical replication reference)
CREATE PUBLICATION orders_pub FOR TABLE orders;
