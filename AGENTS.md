# AGENTS.md — AI Coding Agent Onboarding & Operating Manual

Welcome, Agent. Read this file **before** writing any code or running commands in this repository.

## 1. Mission
Build **Hesabdar**, a portable, single-click Windows desktop app (`.NET 8` + `WebView2` + `React/TypeScript/Tailwind`) that safely opens **Holoo Accounting** Microsoft SQL Server `.bak` backup files using the local SQL Server instance already installed on the user's Windows PC, and provides modern interactive filtering, viewing, and PDF/Excel exporting for **Account Ledgers (دفتر معین)** and **Official Invoices (فاکتور رسمی)**.

## 2. Mandatory Reading Order
Before starting any task, read:
1. `docs/ARCHITECTURE.md` — Tech stack, process model, and folder structure.
2. `docs/REQUIREMENTS.md` — Exact functional requirements and UI controls.
3. `docs/HOLOO_SCHEMA.md` — Table/column names, Jalali dates, and Persian encoding rules.
4. `docs/ROADMAP.md` — Current phase scope and acceptance criteria.

## 3. Non-Negotiable Safety Guardrails
1. **NEVER touch live Holoo databases.**
   - Never query, alter, detach, overwrite, or drop `Holoo1` or any database not prefixed with `Hesabdar_Temp_`.
   - Every `.bak` file MUST be restored with a unique temporary database name (e.g., `Hesabdar_Temp_<shortGuid>`) and `WITH MOVE` pointing physical `.mdf`/`.ldf` files to a dedicated subfolder in `%TEMP%\Hesabdar\` or SQL Server's `InstanceDefaultDataPath`.
2. **Strict Read-Only Access.**
   - After `RESTORE DATABASE ... WITH RECOVERY`, set the temporary database to `READ_ONLY` (`ALTER DATABASE [Hesabdar_Temp_...] SET READ_ONLY WITH ROLLBACK IMMEDIATE`) and ensure all application queries are strictly `SELECT`-only.
   - Always drop the temporary database and delete its temp `.mdf`/`.ldf` files on app exit or when loading a new `.bak` file (with graceful error handling if cleanup fails).
3. **Never hardcode credentials or user-specific paths.**
   - Use Windows Integrated Security (`Trusted_Connection=True;TrustServerCertificate=True;`) by default, with optional SQL auth fallback in UI settings if ever needed.
   - Auto-discover local SQL Server instances (`.\SQLEXPRESS`, `.\HOLOO`, `(local)`, `localhost\SQLEXPRESS`, `(localdb)\MSSQLLocalDB`).
4. **Never commit real `.bak` files or customer financial data.**
   - `.gitignore` must exclude `*.bak`, `*.mdf`, `*.ldf`, `*.xlsx`, `*.pdf`, and any test data exports.

## 4. Technical & Coding Standards
### Backend (`src/Hesabdar.Desktop` — C# / .NET 8)
- Target `net8.0-windows`, `UseWindowsForms=true` (or WPF) hosting `Microsoft.Web.WebView2`.
- Embed an in-process ASP.NET Core Minimal API bound strictly to `http://127.0.0.1:0` (ephemeral port) protected by a per-session random `X-Hesabdar-Token` header injected into WebView2 or passed via secure preload.
- Use `Microsoft.Data.SqlClient` with parameterized queries everywhere (zero string-concatenated SQL values).
- Keep database queries modular inside `Services/Repositories/` so schema adjustments from the Schema Inspector are isolated to one place.
- Clean, async/await code with structured JSON error responses (`{ error, code, details }`).

### Frontend (`src/Hesabdar.Web` — React 18 + TypeScript + Vite + Tailwind CSS)
- Strict TypeScript (`strict: true`, no `any`).
- Full **RTL** (`dir="rtl"`, `lang="fa"`) across all layouts, tables, modals, and print views.
- Use **Vazirmatn** (bundled locally in `public/fonts` so the app works 100% offline with zero external CDN dependencies).
- Normalize Persian/Arabic characters (`ي` → `ی`, `ك` → `ک`) in both search queries and display helpers.
- Format all currency amounts with thousand separators (e.g., `23,935,000`) and support Persian numerals (`۰-۹`) in print views.
- Print/PDF views MUST use dedicated `@media print` CSS with `@page { size: A4; margin: 10mm; }` so WebView2's native print-to-PDF produces crisp, exact A4 documents matching Holoo's official layouts.

## 5. Git & Collaboration Rules (Fork Workflow)
- **Target Repository:** `https://github.com/contrarianist/Hesabdar` (this fork ONLY).
- Always create the designated phase feature branch from `main` (see `docs/ROADMAP.md`).
- Keep commits atomic and descriptive (`feat(loader): implement safe isolated .bak restore`).
- After verifying your build/tests pass cleanly, **open a PR and merge your feature branch into `main` on `contrarianist/Hesabdar`** (or merge directly into `contrarianist/Hesabdar`'s `main`).
- **DO NOT open any Pull Request to the upstream repository.** Upstream PRs are handled separately after review.
- Never force-push to `main`.

## 6. Build & Verification Commands (Target Structure)
Once Phase 1 is scaffolded:
```bash
# 1. Build frontend
cd src/Hesabdar.Web && npm install && npm run build

# 2. Copy dist to desktop wwwroot (automated via .csproj target) & build backend
dotnet build src/Hesabdar.Desktop/Hesabdar.Desktop.csproj -c Release

# 3. Publish portable Windows executable
dotnet publish src/Hesabdar.Desktop/Hesabdar.Desktop.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
```
