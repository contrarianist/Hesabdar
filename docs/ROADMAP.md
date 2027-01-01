# Implementation Roadmap

Development is organized into **4 incremental phases**, each on its own feature branch in `contrarianist/Hesabdar`, verified against the real `AutoHoloo1` backup before advancing.

---

## Phase 1: Core Desktop Shell, Safe `.bak` Loader & Schema Inspector
- **Branch:** `feat/phase1-core-loader`
- **Deliverables:**
  1. `.NET 8` WinForms + `WebView2` host + embedded Kestrel Minimal API (`127.0.0.1:0` with session token).
  2. `React + TypeScript + Vite + Tailwind CSS` RTL shell with bundled Vazirmatn font.
  3. `SqlInstanceDiscovery` + `BackupRestoreService` (safe isolated `Hesabdar_Temp_*` restore with `WITH MOVE`, `READ_ONLY`, and automatic cleanup on switch/exit).
  4. Backup Loader UI (native file picker + drag-and-drop, accepts extensionless files like `AutoHoloo1`, connection settings).
  5. **Schema Inspector** UI (list tables + row counts, preview rows, **Export Schema JSON** for Phase 2/3 verification).
  6. GitHub Actions workflow (`.github/workflows/build.yml`) that builds `Hesabdar.exe` on `windows-latest`.
- **Definition of Done:**
  - User double-clicks `Hesabdar.exe`, drops `AutoHoloo1`, sees restored tables with readable Persian text, and exports the Schema JSON report without touching `Holoo1`.

---

## Phase 2: Account Ledger / Statement (`دفتر معین / صورتحساب اشخاص`)
- **Branch:** `feat/phase2-ledger-report`
- **Deliverables:**
  1. Verified SQL queries against the Phase 1 Schema JSON report.
  2. `LedgerService` & API endpoints (`/api/ledger/customers`, `/api/ledger/brokers`, `/api/ledger/report`, `/api/ledger/export/excel`).
  3. Full Filter Panel matching all Holoo `نمایش دفتر معین` options (party search, group select, Jalali date/voucher range, temp vouchers, voided invoices, item breakdown, net after discount, broker filter, sorting).
  4. Interactive Ledger Table with running balance, `بد`/`بس` status, totals, and Persian number-to-words.
  5. A4 Portrait Print/PDF view matching Holoo's statement template + Excel (`.xlsx`) export via `ClosedXML`.
- **Definition of Done:**
  - Statement numbers for a sample customer (e.g., `ایزو پایپ`, code `00011`) match Holoo's output to the exact Rial.

---

## Phase 3: Official Invoices (`فاکتور فروش کالا و خدمات`)
- **Branch:** `feat/phase3-official-invoices`
- **Deliverables:**
  1. `InvoiceService` & API endpoints (`/api/invoices/types`, `/api/invoices`, `/api/invoices/{id}`, `/api/invoices/export/excel`).
  2. Invoice Explorer UI with type selector (`فروش`, `خرید`, etc.), invoice number range (`از ... تا ...`), customer search, and Jalali date filters.
  3. Official A4 Landscape Invoice Print/PDF template with Seller Info, Buyer Info, 11-column line item table, totals, payment terms (`نقدی`/`غیرنقدی`), Persian number-to-words, and signature blocks.
  4. Batch print/PDF for an invoice number range + Excel export.
- **Definition of Done:**
  - Invoice #1 (`پایا بسپار`, `1393/04/01`, total `18,480,000` Rials) renders with identical figures, VAT/levy breakdown, and layout to Holoo's preview.

---

## Phase 4: Polish, Packaging & Upstream Pull Request
- **Branch:** `chore/phase4-release-polish`
- **Deliverables:**
  1. Edge-case hardening (large backups, missing company metadata, SQL permission fallbacks, startup orphan-DB cleanup).
  2. Single-file portable release build via GitHub Actions (`Hesabdar-win-x64.exe`).
  3. Final README screenshots & user guide in Persian.
  4. Clean Pull Request from `contrarianist/Hesabdar` to the upstream repository.
