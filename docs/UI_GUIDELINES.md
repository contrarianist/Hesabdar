# UI/UX & Print Guidelines

## 1. Visual Identity & Usability
- **Language & Direction:** 100% Persian (`fa-IR`), `dir="rtl"`.
- **Typography:** Bundle **Vazirmatn** (Regular 400, Medium 500, Bold 700) locally in `src/Hesabdar.Web/public/fonts/` — **zero external CDN calls** so the app works completely offline.
- **Theme:** Clean, calm, high-contrast financial workspace (light mode default with slate/neutral surfaces, subtle borders, crisp tabular numbers `font-variant-numeric: tabular-nums`, indigo/teal primary accents, emerald for `بس`/credit, rose for `بد`/debit).
- **Layout:**
  - Persistent compact right-hand sidebar (RTL) with:
    1. **بارگذاری بکاپ** (Backup Loader & Status)
    2. **دفتر معین** (Account Ledger)
    3. **فاکتورها** (Official Invoices)
    4. **بررسی ساختار دیتابیس** (Schema Inspector — collapsible/advanced)
  - Top status bar showing currently loaded `.bak` filename, original DB name, and quick "تغییر فایل بکاپ" button.

## 2. Persian Formatting Standards
- **Numbers:**
  - Use thousand separators (`18,480,000` or `۱۸,۴۸۰,۰۰۰`).
  - Use **tabular numerals** (`tabular-nums`) in all financial tables so digits align vertically.
  - Provide a clean utility `toPersianDigits(str)` for print/PDF views to match official Iranian accounting standards.
- **Number to Persian Words (`تبدیل عدد به حروف`):**
  - Implement a well-tested utility (unit-tested for 0, thousands, millions, billions, trillions) outputting e.g. `بیست و سه میلیون و نهصد و سی و پنج هزار ریال`.
- **Dates:**
  - Use Jalali (`YYYY/MM/DD`) everywhere.
  - Allow both calendar popup selection and fast keyboard typing (`1393/01/01`).

## 3. Print & PDF Export Standards
- Use WebView2's native printing (`window.print()`) paired with dedicated `@media print` stylesheets:
  - Hide navigation sidebar, filter controls, and action buttons (`print:hidden`).
  - Use crisp black-on-white borders (`1px solid #000`) for official tables.
  - Repeat `<thead>` on every printed page (`display: table-header-group`).
  - Prevent table rows from splitting across pages (`break-inside: avoid`).
  - **Ledger (`دفتر معین`):** A4 Portrait (`@page { size: A4 portrait; margin: 10mm; }`).
  - **Official Invoice (`فاکتور رسمی`):** A4 Landscape (`@page { size: A4 landscape; margin: 8mm; }`) to comfortably fit all 11 official columns without wrapping numbers.
