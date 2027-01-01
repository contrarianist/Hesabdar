# Functional Requirements

This specification captures all required capabilities derived from Holoo Apex workflows and target report outputs.

---

## Module 1: Backup Loader & Schema Inspector (Phase 1)

### 1.1 Opening a Backup File
- Accept **any** Holoo SQL Server backup file (with `.bak` extension or extensionless like `AutoHoloo1`).
- Support both **file picker button** (native Windows dialog) and **drag-and-drop** onto the app window.
- Automatically detect local SQL Server Express instance (`.\SQLEXPRESS`, etc.) and display connection status.
- Allow manual SQL Server connection settings (Server/Instance name, Windows Auth vs SQL Auth) in a collapsible settings panel.
- Show clear progress feedback during `Inspecting → Restoring → Ready`.
- Display loaded backup metadata: Original DB Name (e.g., `Holoo1`), Backup Date, Fiscal Year / Company Name (if available in settings tables), and total tables count.

### 1.2 Schema Inspector (Built-in Diagnostic Tool)
Because Holoo versions (`Holoo Apex`, `Holoo 7`, etc.) have minor table/column differences, Phase 1 includes a **Schema Inspector** tab:
- List all user tables in the restored backup with row counts.
- Search tables and preview top 50 rows of any table (with proper Persian text rendering).
- One-click **"Export Schema Report (JSON)"** button that exports table names, column names, data types, and sample non-sensitive metadata for core accounting tables (`CUSTOMER`, `FACTURE`, `FACTART`, `ARTICLE`, `SANAD*`, `S_DATA*`, `ACOUNT*`, `MSETUP*`, `CHECK*`) so developers/agents can verify exact SQL mappings.

---

## Module 2: Account Ledger / Statement — دفتر معین / صورتحساب اشخاص (Phase 2)

### 2.1 Filter Panel (Matching Holoo's "نمایش دفتر معین")
1. **Account / Party Selection (انتخاب شخص مورد نظر):**
   - Fast searchable dropdown/combobox with instant Persian fuzzy search (normalized `ی`/`ک`) showing both **Party Name** (`C_Name`) and **Code** (`C_Code`).
   - Option for **Group Selection (انتخاب گروهی)** by customer group/category.
2. **Date & Document Range (محدوده نمایش):**
   - Radio options:
     - **نمایش کل حساب** (Full account history)
     - **نمایش حساب در تاریخ** (Single Jalali date, e.g., `1405/10/08`)
     - **نمایش حساب مابین تاریخ‌های** (Jalali date range: `از تاریخ` to `تا تاریخ`)
     - **نمایش مابین شماره سندهای** (Document number range: `از` to `تا`)
   - Jalali date picker with manual keyboard input (`YYYY/MM/DD`).
3. **Intermediary / Broker Filter (انتخاب واسطه):**
   - Toggle + dropdown to filter by intermediary/marketer (`Vaseteh`).
4. **Sorting (مرتب‌سازی بر اساس):**
   - Sort by `تاریخ ثبت` (Document Date), `شماره سند` (Document Number), or `شماره ثبت`.
5. **Display & Accounting Options (Checkboxes):**
   - `نمایش بدون سندهای موقت` (Exclude temporary/draft vouchers)
   - `نمایش اسناد با شماره ثابت` (Show permanent voucher numbers)
   - `با توضیحات ردیف` / `شرح با توضیحات کل سند` (Include line-level vs header-level descriptions)
   - `نمایش مبلغ خالص فاکتور پس از کسر تخفیف` (Show net invoice amount after discount)
   - `عدم نمایش تیتر گزارش` (Hide report header on print)
   - `نمایش توضیحات فاکتور` (Show invoice comments)
   - `نمایش شماره مالیاتی` (Show tax ID / شماره مالیاتی)
   - `نمایش با فاکتورهای ابطالی` / `فقط فاکتورهای ابطالی` (Include / only voided invoices)
   - `نمایش معین بهمراه کالا و اسناد` (Expand invoice line items & linked documents inside the ledger)
   - `عدم نمایش جمع بد / بس اولیه و مانده نهایی` (Hide opening/closing totals)
   - `بدون احتساب سطر منقول از صفحه قبل` (Omit carried-forward balance row)
   - `وسط چین شدن ستون اعداد` (Center-align numeric columns)
   - `نمایش تعداد سطر در هر صفحه از گزارش` (Configurable rows per print page, default `30`)

### 2.2 Report Table & Calculations
- **Header Block:** Company Name (e.g., `آذین نگارخاوران`), Report Title (`حساب معین`), Date Range (`انتخاب تاریخ از ... تا ...`), Print Date (`تاریخ تنظیم گزارش`), Party Name (`صورتحساب شرکت: ...`), Party Code (`کد: ...`), Phone/Mobile, Address, Page Number.
- **Columns (RTL order):**
  1. `ردیف` (Row #)
  2. `شماره ثبت سند` (Voucher #)
  3. `تاریخ` (Jalali Date)
  4. `شرح` (Description — including invoice refs, cheque numbers, bank transfers, and optional expanded items)
  5. `بدهکار` (Debit)
  6. `بستانکار` (Credit)
  7. `باقیمانده` (Running Balance — absolute value)
  8. `تش` (Status: `بد` for Debit balance, `بس` for Credit balance, `---` for zero)
- **Footer Block:**
  - Total Debit (`جمع بدهکار`), Total Credit (`جمع بستانکار`), Final Balance (`باقیمانده نهایی`) + `بد`/`بس`.
  - Final balance written out in Persian words (e.g., `بیست و سه میلیون و نهصد و سی و پنج هزار ریال`).
- **Exports:**
  - **Print / Save as PDF** (clean A4 portrait layout matching Holoo's statement format).
  - **Export to Excel (`.xlsx`)** with RTL sheet direction, formatted numbers, and summary row.

---

## Module 3: Official Invoices — فاکتور فروش کالا و خدمات (Phase 3)

### 3.1 Filter & Selection Panel
- **Invoice Type (نوع فاکتور):** Dropdown supporting Sales (`فروش`), Purchase (`خرید`), Sales Return (`برگشت از فروش`), Purchase Return (`برگشت از خرید`), Proforma (`پیش‌فاکتور`), etc.
- **Invoice Number Range (نمایش مابین شماره‌های):** `از` (From #) `تا` (To #).
- **Additional Interactive Filters:** Search by Buyer Name (`طرف حساب`), Jalali Date Range, Item Name/Code, Payment Type (`نقدی` / `غیرنقدی`), and Voided status.
- **Batch Navigation:** Browse matched invoices in a clean list/table, click any invoice to preview, or batch-print/export multiple invoices in a range.

### 3.2 Official Invoice View & A4 Print/PDF Layout
Matches the standard Iranian Official Invoice (`فاکتور فروش کالا و خدمات`):
- **Top Header:** Title (`فاکتور فروش کالا و خدمات`), Invoice Number (`شماره فاکتور`), Jalali Date (`تاریخ`).
- **Seller Info Box (`مشخصات فروشنده`):** Legal/Person Name, Economic Code (`شماره اقتصادی`), National ID (`شماره ملی`), Registration No (`شماره ثبت`), Postal Code (`کد پستی ۱۰ رقمی`), Phone/Fax, Address.
- **Buyer Info Box (`مشخصات خریدار`):** Legal/Person Name, Economic Code, National ID, Registration No, Postal Code, Phone/Fax, Address.
- **Line Items Table (`مشخصات کالا یا خدمات مورد معامله — کلیه مبالغ به ریال می‌باشد`):**
  1. `ردیف` (Row #)
  2. `کد کالا` (Item Code)
  3. `شرح کالا یا خدمت` (Item Description)
  4. `تعداد / مقدار` (Quantity)
  5. `واحد` (Unit — e.g., `بطری`, `عدد`)
  6. `مبلغ واحد` (Unit Price)
  7. `مبلغ کل` (Gross Line Total)
  8. `مبلغ تخفیف` (Discount)
  9. `مبلغ کل پس از کسر تخفیف` (Net After Discount)
  10. `جمع مالیات و عوارض` (VAT & Levy)
  11. `جمع مبلغ کل بعلاوه جمع مالیات و عوارض با احتساب تخفیف` (Final Line Total)
- **Totals & Footer:**
  - `جمع کل` row summing Gross, Discount, Net, VAT/Levy, and Grand Total.
  - Grand Total in Persian words (e.g., `هجده میلیون و چهارصد و هشتاد هزار ریال`).
  - Payment terms checkboxes: `شرایط و نحوه فروش: [ ] نقدی   [x] غیر نقدی`.
  - Notes (`توضیحات`).
  - Signature boxes: `مهر و امضاء فروشنده` and `مهر و امضاء خریدار`.
- **Exports:** Single or multi-page **Print / Save as PDF** (A4 Landscape or Portrait matching official layout) and **Excel (`.xlsx`)** export (both invoice summary list and line-item detail).
