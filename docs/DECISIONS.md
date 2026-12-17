# Architectural Decision Records (ADR)

Dokumen ini mencatat keputusan arsitektur dan asumsi teknis yang diambil sepanjang pengembangan **Mini ERP - Inventory & Purchase Order System**.

---

## ADR-001: Runtime .NET 10 LTS

- **Tanggal:** 2026-12-16
- **Status:** Diterima
- **Konteks:** PRD menetapkan target `.NET 10 LTS` (dengan fallback `.NET 8 LTS` bila SDK tidak tersedia).
- **Keputusan:** Menggunakan `.NET 10 LTS` (`net10.0`) karena SDK `10.0.116` tersedia resmi pada lingkungan pengembangan Ubuntu 24.04.4 LTS maupun Docker (`mcr.microsoft.com/dotnet/sdk:10.0` dan `aspnet:10.0-alpine`).
- **Konsekuensi:** Memanfaatkan fitur performa terbaru .NET 10 dan dukungan LTS, serta konsisten antara lokal, Docker, dan GitHub Actions.

---

## ADR-002: ASP.NET Core Controllers (Bukan Minimal API)

- **Tanggal:** 2026-12-16
- **Status:** Diterima
- **Konteks:** PRD §3 memperbolehkan memilih Controllers atau Minimal API secara konsisten.
- **Keputusan:** Menggunakan **ASP.NET Core Controllers** (`AddControllers()` / `MapControllers()`) di `MiniErp.Api`.
- **Alasan:** Struktur controller dengan atribut `[Authorize(Roles = ...)]`, `[ProducesResponseType]`, dan pemisahan tegas dari Application Services lebih jelas untuk domain ERP berskala enterprise. Controller tidak boleh berisi logika bisnis.

---

## ADR-003: Ruang Lingkup Endpoint User (Ketat Mengikuti PRD §8)

- **Tanggal:** 2026-12-16
- **Status:** Diterima
- **Konteks:** PRD §5 menyebut Admin mengelola user & master data, tetapi spesifikasi API PRD §8 tidak mencantumkan endpoint `/users` dan menetapkan 4 user seed (`admin`, `purchaser`, `approver`, `warehouse`).
- **Keputusan:** Mengikuti tabel API PRD §8 secara ketat (tanpa endpoint `/api/v1/users`) dan menggunakan 4 user seed berbasis environment variable untuk menjaga ruang lingkup tetap fokus pada alur utama SAP MM.
- **Konsekuensi:** Mengurangi scope creep; manajemen user lewat API dapat ditambahkan nanti bila diperlukan di luar scope inti.

---

## ADR-004: Layered Clean Architecture Tanpa MediatR

- **Tanggal:** 2026-12-16
- **Status:** Diterima
- **Konteks:** PRD §4 meminta Clean Architecture sederhana tanpa MediatR, dengan arah dependensi `Domain <- Application <- Infrastructure <- Api`.
- **Keputusan:** Menggunakan Application Services biasa dengan interface abstraksi di `MiniErp.Application` dan implementasi di `MiniErp.Infrastructure`. Batas dependensi dijaga oleh automated Architecture Test di `MiniErp.UnitTests` (`CP-0.4`).

---

## ADR-005: Integration Testing Menggunakan Testcontainers PostgreSQL 16

- **Tanggal:** 2026-12-16
- **Status:** Diterima
- **Konteks:** PRD §2 poin 6 melarang EF Core InMemory provider karena tidak mereplikasi perilaku PostgreSQL (`xmin`, sequence, `CHECK` constraint, `jsonb`, transaksi & `EXPLAIN`).
- **Keputusan:** Seluruh integration test di `MiniErp.IntegrationTests` menggunakan `WebApplicationFactory<Program>` dipadukan dengan `Testcontainers.PostgreSql` image `postgres:16-alpine`.

---

## ADR-006: FluentAssertions v7 (Apache-2.0)

- **Tanggal:** 2026-12-16
- **Status:** Diterima
- **Konteks:** PRD §3 menentukan xUnit + FluentAssertions. Mulai v8, FluentAssertions beralih ke lisensi komersial untuk penggunaan korporat.
- **Keputusan:** Mengunci `FluentAssertions` pada versi `7.2.0` (lisensi Apache-2.0) agar aman untuk portofolio publik dan bebas peringatan lisensi.

---

## ADR-007: Konvensi Path Endpoint

- **Tanggal:** 2026-12-16
- **Status:** Diterima
- **Konteks:** PRD §8 menetapkan semua endpoint memakai prefix `/api/v1` kecuali login (`POST /auth/login`), dan checkpoint `CP-0.3` / `CP-6.6` memanggil `GET /health`.
- **Keputusan:**
  - `GET /health` berada di root path `/health` (publik).
  - `POST /auth/login` berada di `/auth/login` (publik, mulai Fase 1).
  - Seluruh resource bisnis lainnya berada di bawah prefix `/api/v1/...`.

---

## ADR-008: Immutabilitas Kode Master Data & Format Audit Log (`jsonb`)

- **Tanggal:** 2026-12-17
- **Status:** Diterima
- **Konteks:** Pada sistem ERP (SAP LFA1/MARA/T001L), kode master data (`vendors.code`, `materials.code`, `warehouses.code`) merupakan kunci bisnis yang direferensikan lintas dokumen.
- **Keputusan:**
  - Kode master data dinormalisasi ke huruf besar saat pembuatan (`POST`) dan bersifat **immutable** saat pembaruan (`PUT`); `PUT` hanya mengubah atribut deskriptif (`name`, `email`, `phone`, `address`, `description`, `base_uom`, `standard_price`).
  - Penghapusan (`DELETE`) menerapkan soft delete (`is_active = false`, BR-12).
  - `AuditSaveChangesInterceptor` menyimpan diff kolom bisnis (`snake_case`) dalam format `jsonb` pada `audit_logs.old_values` dan `audit_logs.new_values` secara atomik dalam transaksi `SaveChangesAsync` yang sama.

---

## ADR-009: Validasi PO Draft vs Submit (BR-03), Concurrency `xmin` & Sequence PO

- **Tanggal:** 2026-12-17
- **Status:** Diterima
- **Konteks:** BR-03 mewajibkan minimal 1 item serta vendor & material aktif saat **Submit** PO (`CP-2.8`), sementara pembuatan PO berstatus `Draft` dapat dipakai untuk menyimpan draft awal sebelum lengkap.
- **Keputusan:**
  - `POST /api/v1/purchase-orders` (Draft) memvalidasi keberadaan referensi master data (404 jika tidak ditemukan) dan memperbolehkan item kosong saat masih Draft; seluruh syarat ketat BR-03 (minimal 1 item, vendor/material/warehouse aktif) ditegakkan saat `POST /api/v1/purchase-orders/{id}/submit`.
  - Penomoran PO memakai PostgreSQL sequence `po_number_seq` (`SELECT nextval('po_number_seq')`) dengan format `PO-{YYYY}-{000001}` agar aman terhadap duplikasi di bawah request paralel (BR-01).
  - Optimistic concurrency pada `purchase_orders` memakai kolom sistem PostgreSQL `xmin` melalui EF Core `.IsRowVersion()` sehingga dua approval bersamaan hanya meluluskan tepat satu request dan mengembalikan `409 Conflict` untuk sisanya (CP-2.7).
  - Sesuai diagram state machine PRD §7 dan BR-14, PO berstatus `Draft`, `Submitted`, atau `Approved` dapat di-`Cancel` selama belum memiliki Goods Receipt (`received_qty == 0`).

---

## ADR-010: Transaksi Atomik Goods Receipt, Ledger Stok & Strategi Retry `xmin` (BR-08, BR-11)

- **Tanggal:** 2026-12-17
- **Status:** Diterima
- **Konteks:** Posting Goods Receipt (tipe `101`) memperbarui `goods_receipts`, `goods_receipt_items`, `purchase_order_items`, `purchase_orders`, `stock_balances`, `stock_movements`, dan `audit_logs` secara serentak, sementara Goods Issue (tipe `261`) dapat terjadi secara paralel pada material+gudang yang sama.
- **Keputusan:**
  - `IUnitOfWork.ExecuteWithOptimisticConcurrencyRetryAsync` membungkus seluruh operasi GR dan Goods Issue dalam satu transaksi DB atomik dengan retry otomatis hingga **3 kali** (4 total percobaan) khusus untuk `DbUpdateConcurrencyException` (`xmin`) atau konflik insert baris pertama `ux_stock_balances_material_id_warehouse_id`.
  - Di antara tiap retry, `DbContext.ChangeTracker.Clear()` dijalankan dan transaksi sebelumnya telah di-rollback penuh agar tidak pernah ada movement yatim (`orphan movement`) ataupun inkonsistensi ledger (`SUM(stock_movements.quantity) == stock_balances.quantity`).
  - Konflik domain (stok kurang, over-delivery, status PO invalid) tidak pernah di-retry dan langsung di-rollback serta dipetakan ke HTTP `409 Conflict`.
  - Indeks komposit `ix_stock_movements_material_id_warehouse_id_posted_at` didefinisikan dengan `posted_at DESC` untuk mendukung query ledger Fase 4 (`CP-4.2` & `CP-4.6`) secara optimal.

---

## ADR-011: Correlation ID, Production ProblemDetails Hardening & Coverage Gate

- **Tanggal:** 2026-12-17
- **Status:** Diterima
- **Konteks:** PRD §9 dan Fase 5 mewajibkan tidak ada kebocoran stack trace pada response mode Production (`CP-5.2`), korelasi log lintas request, dan code coverage minimal 70% pada `MiniErp.Domain` dan `MiniErp.Application` (`CP-5.1`).
- **Keputusan:**
  - `CorrelationIdMiddleware` dipasang paling depan pada pipeline HTTP: membaca header `X-Correlation-Id` (bila valid) atau membangkitkan UUID ringkas, menyematkannya ke `HttpContext.TraceIdentifier`, response header `X-Correlation-Id`, Serilog `LogContext`, serta field `correlationId` pada semua response RFC 7807 `ProblemDetails`.
  - Di luar environment `Development` (termasuk `Production`), `GlobalExceptionMiddleware` selalu menyembunyikan detail pengecualian internal maupun stack trace dan hanya mengembalikan pesan generik `500 Internal Server Error` berformat `application/problem+json`.
  - Uji coverage dijalankan dengan `coverlet.collector` (`XPlat Code Coverage`) dan diverifikasi terpisah maupun gabungan untuk `MiniErp.Domain` dan `MiniErp.Application` minimal `>= 70%`.

