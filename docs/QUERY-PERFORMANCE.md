# PostgreSQL Query Performance, Indexing & `jsonb` Audit Queries

Dokumen ini mendokumentasikan verifikasi efisiensi query PostgreSQL 16 pada **Mini ERP - Inventory & Purchase Order System** (Checkpoint `CP-4.5` dan `CP-4.6`).

---

## 1. Verifikasi Index `stock_movements` pada 10.000 Baris (`CP-4.6`)

### Definisi Index
Pada migrasi `AddGoodsReceiptsAndInventory`, tabel `stock_movements` memiliki composite B-tree index berikut:

```sql
CREATE INDEX ix_stock_movements_material_id_warehouse_id_posted_at
    ON stock_movements (material_id, warehouse_id, posted_at DESC);
```

Urutan kolom `(material_id, warehouse_id, posted_at DESC)` menyelaraskan filter kesetaraan (`material_id`, `warehouse_id`) dan filter rentang + pengurutan menurun (`posted_at DESC`) yang digunakan endpoint `GET /api/v1/stock/movements`.

### Skenario Uji
Diotomatisasi pada `tests/MiniErp.IntegrationTests/QueryEfficiencyIntegrationTests.cs` (`ExplainStockMovementsQuery_With10000Rows_UsesCompositeIndexInsteadOfSeqScan_AndJsonbAuditQueryWorks`):
- Engine: **PostgreSQL 16** (`postgres:16-alpine` via Testcontainers).
- Dataset: **10.000 baris** `stock_movements` terdistribusi pada 10 material × 2 gudang selama rentang 60 hari (`generate_series(1, 10000)`), diikuti `ANALYZE stock_movements;`.

### Query yang Diuji
```sql
EXPLAIN (ANALYZE, BUFFERS)
SELECT id, material_id, warehouse_id, movement_type, quantity,
       reference_type, reference_id, posted_at, posted_by
FROM stock_movements
WHERE material_id = @materialId
  AND warehouse_id = @warehouseId
  AND posted_at >= @fromDate
  AND posted_at <= @toDate
ORDER BY posted_at DESC
LIMIT 20 OFFSET 0;
```

### Hasil `EXPLAIN (ANALYZE, BUFFERS)` Nyata
```text
Limit  (cost=0.29..35.80 rows=20 width=109) (actual time=0.029..0.122 rows=20 loops=1)
  Buffers: shared hit=12
  ->  Index Scan using ix_stock_movements_material_id_warehouse_id_posted_at on stock_movements  (cost=0.29..888.10 rows=500 width=109) (actual time=0.026..0.068 rows=20 loops=1)
        Index Cond: ((material_id = 'd130e31b-ffb6-46d6-923a-c94fdc5a6bb3'::uuid) AND (warehouse_id = 'd8d1a775-1352-4b99-b216-da3a5a822d34'::uuid) AND (posted_at >= '2026-12-10 09:14:42.398859+00'::timestamp with time zone) AND (posted_at <= '2026-12-17 09:14:42.398876+00'::timestamp with time zone))
        Buffers: shared hit=12
Planning Time: 0.085 ms
Execution Time: 0.178 ms
```

### Analisis
- **Menggunakan `Index Scan`** pada `ix_stock_movements_material_id_warehouse_id_posted_at` (bukan `Seq Scan`).
- **Tanpa node `Sort`**: karena kolom ke-3 index didefinisikan `posted_at DESC`, PostgreSQL langsung berhenti membaca setelah 20 baris teratas (`LIMIT 20`).
- **I/O sangat kecil**: hanya `12` shared buffer hits dan total waktu eksekusi **`0.178 ms`**.

---

## 2. Verifikasi Bebas N+1 Query (`CP-4.5`)

Seluruh endpoint list & laporan memakai `AsNoTracking()` dan SQL projection langsung (`.Select(...)`). Test otomatis `ListAndReportEndpoints_MaintainConstantSqlQueryCount_WithoutNPlusOne` memverifikasi lewat EF Core `DbCommandInterceptor` bahwa jumlah perintah SQL tetap konstan (**2 query**: `COUNT(*)` + 1 `SELECT` terproyeksi) ketika jumlah data ditingkatkan 5× lipat (5 baris -> 25 baris):

| Endpoint | SQL Queries (5 baris) | SQL Queries (25 baris) | Pola SQL |
| --- | --- | --- | --- |
| `GET /api/v1/purchase-orders` | 2 | 2 | `COUNT` + `SELECT` join `vendors` & agregasi item |
| `GET /api/v1/goods-receipts` | 2 | 2 | `COUNT` + `SELECT` join `purchase_orders` & agregasi item |
| `GET /api/v1/stock/balances` | 2 | 2 | `COUNT` + `SELECT` join `materials` & `warehouses` |
| `GET /api/v1/stock/movements` | 2 | 2 | `COUNT` + `SELECT` paginated subquery + join master |
| `GET /api/v1/reports/open-purchase-orders` | 2 | 2 | `COUNT` + 1 `LEFT JOIN` projection header + item sisa qty |
| `GET /api/v1/audit-logs` | 2 | 2 | `COUNT` + `SELECT` paginated urut `timestamp DESC` |

---

## 3. Contoh Pemakaian PostgreSQL `jsonb` pada `audit_logs`

Kolom `audit_logs.old_values` dan `audit_logs.new_values` bertipe PostgreSQL **`jsonb`**, sehingga auditor dapat langsung mengkueri perubahan atribut bisnis secara spesifik menggunakan operator JSON PostgreSQL (`->>`, `?`, `@>`):

### Contoh 1: Melacak seluruh approval Purchase Order (transisi status `Submitted -> Approved`)
```sql
SELECT
    entity_id AS po_id,
    old_values ->> 'status' AS previous_status,
    new_values ->> 'status' AS new_status,
    new_values ->> 'approved_by' AS approved_by,
    timestamp
FROM audit_logs
WHERE entity_name = 'PurchaseOrder'
  AND old_values ->> 'status' = 'Submitted'
  AND new_values ->> 'status' = 'Approved'
ORDER BY timestamp DESC;
```

### Contoh 2: Melacak perubahan harga standar (`standard_price`) pada master `Material`
```sql
SELECT
    entity_id AS material_id,
    (old_values ->> 'standard_price')::numeric AS old_price,
    (new_values ->> 'standard_price')::numeric AS new_price,
    created_by,
    timestamp
FROM audit_logs
WHERE entity_name = 'Material'
  AND action = 'Updated'
  AND old_values ? 'standard_price'
ORDER BY timestamp DESC;
```

### Contoh 3: Melacak pembuatan master material berdasarkan prefix kode menggunakan operator `->>`
```sql
SELECT entity_id, new_values ->> 'code' AS material_code, timestamp
FROM audit_logs
WHERE entity_name = 'Material'
  AND action = 'Created'
  AND new_values ->> 'code' LIKE 'MAT-%'
ORDER BY timestamp DESC;
```

