# Pemetaan Konsep SAP MM (Materials Management)

Mini ERP dirancang meniru alur inti pengadaan dan persediaan pada modul **SAP MM (Materials Management)** secara ringkas dan idiomatik untuk backend modern ASP.NET Core + PostgreSQL.

---

## 1. Pemetaan Entitas, Tabel & Transaction Code (T-Code)

| Konsep Mini ERP | Tabel PostgreSQL | Endpoint API | Padanan SAP MM (T-Code / Tabel) | Penjelasan |
| --- | --- | --- | --- | --- |
| **Vendor Master** | `vendors` | `/api/v1/vendors` | `XK01` / `BP`, tabel `LFA1` | Data pemasok dengan kode unik & soft delete (`is_active`) |
| **Material Master** | `materials` | `/api/v1/materials` | `MM01` / `MM02`, tabel `MARA` | Data barang, satuan dasar (`base_uom`), harga standar (`standard_price`) |
| **Warehouse / Storage Location** | `warehouses` | `/api/v1/warehouses` | `OX09`, tabel `T001L` | Lokasi penyimpanan fisik stok material |
| **Purchase Order Header** | `purchase_orders` | `/api/v1/purchase-orders` | `ME21N` / `ME22N` / `ME23N`, tabel `EKKO` | Dokumen pemesanan pembelian ke vendor beserta status approval |
| **Purchase Order Line Items** | `purchase_order_items` | `/api/v1/purchase-orders` | `ME21N`, tabel `EKPO` | Baris item material, qty pesan, qty diterima, harga satuan, dan gudang tujuan |
| **PO Release / Approval** | `purchase_orders` (`status`, `approved_by`, `approved_at`) | `POST /purchase-orders/{id}/submit`, `approve`, `reject`, `reopen` | `ME29N` (Release Strategy) | Approval satu tingkat dengan **Segregation of Duties (BR-04)** |
| **Goods Receipt (GR)** | `goods_receipts`, `goods_receipt_items` | `POST /api/v1/goods-receipts` | `MIGO` (Movement Type **101**), tabel `MKPF` / `MSEG` | Penerimaan barang dari PO secara atomik yang menambah stok dan memperbarui status PO |
| **Goods Issue (GI)** | `stock_movements`, `stock_balances` | `POST /api/v1/stock/goods-issue` | `MIGO` (Movement Type **261**), tabel `MSEG` | Pengeluaran stok untuk konsumsi produksi/internal; ditolak jika stok akan negatif |
| **Stock Balance** | `stock_balances` | `GET /api/v1/stock/balances` | `MB52` / `MMBE`, tabel `MARD` | Saldo stok terkini per pasangan `(material, warehouse)` |
| **Stock Movement Ledger** | `stock_movements` | `GET /api/v1/stock/movements` | `MB51`, tabel `MSEG` / `MATDOC` | Buku besar pergerakan stok bertanda (`+` masuk, `-` keluar) |
| **Open Purchase Orders Report** | Query proyeksi `purchase_orders` + `purchase_order_items` | `GET /api/v1/reports/open-purchase-orders` | `ME2N` (Selection `WE101` Open GR) | Daftar PO `Approved` / `PartiallyReceived` beserta sisa qty yang belum diterima |
| **Audit Trail** | `audit_logs` (`jsonb`) | `GET /api/v1/audit-logs` | `CDHDR` / `CDPOS` (Change Documents) | Jejak perubahan `old_values` & `new_values` otomatis untuk master data & status dokumen |

---

## 2. Pemetaan Mekanisme ERP Inti

| Mekanisme SAP MM | Implementasi di Mini ERP |
| --- | --- |
| **Number Range (`SNRO`)** | PostgreSQL sequence `po_number_seq` (`PO-YYYY-000001`) dan `gr_number_seq` (`GR-YYYY-000001`) — aman terhadap race condition paralel (BR-01). |
| **Over-Delivery Tolerance (`EKPO-UEBTO`)** | Konfigurasi `Procurement:OverDeliveryTolerancePercent` (default `0%`, BR-07) yang ditegakkan di `PurchaseOrderItem.RecordReceipt`. |
| **Single LUW (Logical Unit of Work) pada `MIGO`** | `GoodsReceiptService.PostAsync` membungkus pembuatan GR, pembaruan `received_qty` & status PO, update `stock_balances`, penulisan `stock_movements` tipe `101`, dan `audit_logs` dalam **satu transaksi PostgreSQL atomik** (BR-08). |
| **Stock Consistency Invariant** | Invariant `SUM(stock_movements.quantity) == stock_balances.quantity` dan `stock_balances.quantity >= 0` dijaga di Domain, transaksi atomik, dan `CHECK` constraint PostgreSQL. |
| **Concurrency Control (`ENQUEUE` / `DEQUEUE`)** | Optimistic Concurrency berbasis kolom sistem PostgreSQL **`xmin`** (`IsRowVersion()`) dengan strategi retry otomatis maksimal **3 kali** sebelum HTTP `409 Conflict` (BR-11). |
| **Segregation of Duties (SoD)** | Pembuat/pengaju PO (`submitted_by`) dilarang menyetujui atau menolak PO yang sama (`approved_by != submitted_by`, BR-04) ditambah pemisahan RBAC (`Purchaser` vs `Approver`). |
| **Deletion Flag (`LFA1-LOEVM` / `MARA-LVORM`)** | Soft delete `is_active = false`, diblokir jika vendor/material masih direferensikan PO yang belum `Received`/`Cancelled` (BR-12). |

---

## 3. Batasan Scope (Sengaja Tidak Dimasukkan)

Sesuai PRD §1, fitur SAP MM lanjutan berikut berada di luar scope inti versi 1.0:
- Purchase Requisition (`ME51N`)
- Logistics Invoice Verification / 3-Way Match (`MIRO`)
- Multi-level approval matrix, multi-currency, dan perhitungan pajak (PPN/VAT)
- Goods Receipt Reversal (Movement Type `102`) — dicadangkan sebagai stretch goal

