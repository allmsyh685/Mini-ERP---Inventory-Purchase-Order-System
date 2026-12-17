# Entity Relationship Diagram (ERD) — Mini ERP

Seluruh tabel menggunakan skema PostgreSQL 16 `snake_case`, primary key `uuid`, serta kolom audit dasar (`created_at`, `created_by`, `updated_at`, `updated_by`).

```mermaid
erDiagram
    users {
        uuid id PK
        varchar username UK
        varchar password_hash
        varchar role
        boolean is_active
        timestamptz created_at
        varchar created_by
        timestamptz updated_at
        varchar updated_by
    }

    vendors {
        uuid id PK
        varchar code UK
        varchar name
        varchar email
        varchar phone
        varchar address
        boolean is_active
        timestamptz created_at
        varchar created_by
        timestamptz updated_at
        varchar updated_by
    }

    materials {
        uuid id PK
        varchar code UK
        varchar description
        varchar base_uom
        numeric standard_price
        boolean is_active
        timestamptz created_at
        varchar created_by
        timestamptz updated_at
        varchar updated_by
    }

    warehouses {
        uuid id PK
        varchar code UK
        varchar name
        boolean is_active
        timestamptz created_at
        varchar created_by
        timestamptz updated_at
        varchar updated_by
    }

    purchase_orders {
        uuid id PK
        varchar po_number UK
        uuid vendor_id FK
        date order_date
        varchar status
        varchar notes
        uuid submitted_by
        uuid approved_by
        timestamptz approved_at
        varchar rejection_reason
        xid xmin "Optimistic concurrency token"
        timestamptz created_at
        varchar created_by
        timestamptz updated_at
        varchar updated_by
    }

    purchase_order_items {
        uuid id PK
        uuid po_id FK
        int line_no
        uuid material_id FK
        numeric ordered_qty
        numeric received_qty
        numeric unit_price
        uuid warehouse_id FK
        timestamptz created_at
        varchar created_by
        timestamptz updated_at
        varchar updated_by
    }

    goods_receipts {
        uuid id PK
        varchar gr_number UK
        uuid po_id FK
        date posting_date
        varchar delivery_note
        uuid posted_by
        timestamptz created_at
        varchar created_by
        timestamptz updated_at
        varchar updated_by
    }

    goods_receipt_items {
        uuid id PK
        uuid gr_id FK
        uuid po_item_id FK
        numeric received_qty
        timestamptz created_at
        varchar created_by
        timestamptz updated_at
        varchar updated_by
    }

    stock_balances {
        uuid id PK
        uuid material_id FK
        uuid warehouse_id FK
        numeric quantity
        xid xmin "Optimistic concurrency token"
        timestamptz created_at
        varchar created_by
        timestamptz updated_at
        varchar updated_by
    }

    stock_movements {
        uuid id PK
        uuid material_id FK
        uuid warehouse_id FK
        int movement_type "101 or 261"
        numeric quantity "Signed: +101 / -261"
        varchar reference_type
        uuid reference_id
        timestamptz posted_at
        uuid posted_by
        timestamptz created_at
        varchar created_by
        timestamptz updated_at
        varchar updated_by
    }

    audit_logs {
        uuid id PK
        varchar entity_name
        uuid entity_id
        varchar action
        jsonb old_values
        jsonb new_values
        uuid user_id
        timestamptz timestamp
        timestamptz created_at
        varchar created_by
        timestamptz updated_at
        varchar updated_by
    }

    vendors ||--o{ purchase_orders : "supplies"
    purchase_orders ||--o{ purchase_order_items : "contains"
    materials ||--o{ purchase_order_items : "ordered_in"
    warehouses ||--o{ purchase_order_items : "destined_for"
    purchase_orders ||--o{ goods_receipts : "received_by"
    goods_receipts ||--o{ goods_receipt_items : "contains"
    purchase_order_items ||--o{ goods_receipt_items : "fulfills"
    materials ||--o{ stock_balances : "tracked_in"
    warehouses ||--o{ stock_balances : "stores"
    materials ||--o{ stock_movements : "moved_as"
    warehouses ||--o{ stock_movements : "recorded_at"
```

---

## PostgreSQL Sequences, Constraints & Indexes

### Sequences (BR-01)
| Sequence | Format Nomor Dokumen | Penggunaan |
| --- | --- | --- |
| `po_number_seq` | `PO-{YYYY}-{000001}` | Penomoran otomatis Purchase Order (bebas duplikat paralel) |
| `gr_number_seq` | `GR-{YYYY}-{000001}` | Penomoran otomatis Goods Receipt |

### CHECK Constraints
| Tabel | Constraint | Ekspresi |
| --- | --- | --- |
| `materials` | `ck_materials_standard_price_non_negative` | `standard_price >= 0` |
| `purchase_order_items` | `ck_purchase_order_items_ordered_qty_positive` | `ordered_qty > 0` |
| `purchase_order_items` | `ck_purchase_order_items_received_qty_non_negative` | `received_qty >= 0` |
| `purchase_order_items` | `ck_purchase_order_items_unit_price_non_negative` | `unit_price >= 0` |
| `goods_receipt_items` | `ck_goods_receipt_items_received_qty_positive` | `received_qty > 0` |
| `stock_balances` | `ck_stock_balances_quantity_non_negative` | `quantity >= 0` |
| `stock_movements` | `ck_stock_movements_movement_type` | `movement_type IN (101, 261)` |
| `stock_movements` | `ck_stock_movements_quantity_non_zero` | `quantity <> 0` |

### Key Indexes
| Tabel | Nama Index | Kolom | Tipe |
| --- | --- | --- | --- |
| `users` | `ux_users_username` | `(username)` | Unique |
| `vendors` | `ux_vendors_code` | `(code)` | Unique |
| `materials` | `ux_materials_code` | `(code)` | Unique |
| `warehouses` | `ux_warehouses_code` | `(code)` | Unique |
| `purchase_orders` | `ux_purchase_orders_po_number` | `(po_number)` | Unique |
| `purchase_orders` | `ix_purchase_orders_status_vendor_id` | `(status, vendor_id)` | Composite |
| `purchase_order_items` | `ux_purchase_order_items_po_id_line_no` | `(po_id, line_no)` | Unique |
| `goods_receipts` | `ux_goods_receipts_gr_number` | `(gr_number)` | Unique |
| `stock_balances` | `ux_stock_balances_material_id_warehouse_id` | `(material_id, warehouse_id)` | Unique |
| `stock_movements` | `ix_stock_movements_material_id_warehouse_id_posted_at` | `(material_id, warehouse_id, posted_at DESC)` | Composite |
| `audit_logs` | `ix_audit_logs_entity_name_entity_id_timestamp` | `(entity_name, entity_id, timestamp)` | Composite |

