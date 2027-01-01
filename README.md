# Hesabdar (حسابدار)

A portable, one-click Windows desktop application for opening, inspecting, filtering, and exporting reports from **Holoo Accounting (نرم‌افزار حسابداری هلو)** SQL Server backup files (`.bak`)—completely offline and outside the Holoo desktop client.

## Why Hesabdar?
Accountants and business owners often need to review historical Holoo backups (e.g., `AutoHoloo1`), run custom filters on account ledgers (**دفتر معین / صورتحساب اشخاص**), or reprint official invoices (**فاکتور فروش کالا و خدمات**) without launching Holoo, switching fiscal years, or risking modifications to live production databases.

**Hesabdar** runs as a single portable `.exe` on any Windows machine where Holoo's local SQL Server (e.g., `.\SQLEXPRESS`) is already installed:
- **Zero Installation & One-Click Launch:** Single portable `.exe` powered by `.NET 8` + `WebView2` + `React`.
- **100% Safe & Read-Only:** Restores `.bak` files into an isolated temporary database (`Hesabdar_Temp_*`) inside `%TEMP%`, never touching or locking the live `Holoo1` database.
- **Modern Persian UI:** Full RTL layout, Jalali (Shamsi) calendar pickers, Vazirmatn typography, instant search, and print-ready A4 PDF & Excel (`.xlsx`) exports.

---

## Documentation Map

Start here to onboard quickly (for both **Human Engineers** and **AI Coding Agents**):

| Document | Purpose |
| :--- | :--- |
| [`AGENTS.md`](./AGENTS.md) | **AI Agent Operating Manual** — Guardrails, coding standards, Git workflow, and critical safety rules. |
| [`docs/ARCHITECTURE.md`](./docs/ARCHITECTURE.md) | Technical stack, desktop shell (`.NET 8 + WebView2 + Local Kestrel API`), safe `.bak` restore engine, and single-file build strategy. |
| [`docs/REQUIREMENTS.md`](./docs/REQUIREMENTS.md) | Detailed functional specifications for Backup Loader, Schema Inspector, Account Ledger (دفتر معین), and Official Invoices (فاکتور). |
| [`docs/HOLOO_SCHEMA.md`](./docs/HOLOO_SCHEMA.md) | Observed Holoo SQL Server database schema, table/column mappings, Persian encoding (`Windows-1256`) & Jalali date handling. |
| [`docs/UI_GUIDELINES.md`](./docs/UI_GUIDELINES.md) | RTL design system, Persian number-to-words rules, A4 print/PDF templates, and UX standards. |
| [`docs/ROADMAP.md`](./docs/ROADMAP.md) | Phased implementation plan with milestones, branch strategy, and Definition of Done. |

---

## Git Workflow (Fork → Upstream PR)
All development happens on feature branches in this fork (`contrarianist/Hesabdar`). Once a phase is verified against real Holoo `.bak` files, changes are merged cleanly and opened as a Pull Request to the upstream repository.
