# System Architecture

## 1. High-Level Overview

Hesabdar is a **hybrid local desktop application** designed for Windows 10/11 machines where Holoo Accounting (and therefore SQL Server Express) is already installed.

```text
+-------------------------------------------------------------------+
|                     Hesabdar.exe (.NET 8 WinForms)                |
|                                                                   |
|  +-----------------------------+   +---------------------------+  |
|  |   WebView2 Browser Window   |   |  Embedded Kestrel API     |  |
|  |   (React + TS + Tailwind)   |<->|  http://127.0.0.1:<port>  |  |
|  |   - RTL Persian UI          |   |  - BackupService          |  |
|  |   - Jalali Filters          |   |  - SchemaInspectorService |  |
|  |   - A4 Print / PDF Export   |   |  - LedgerService          |  |
|  |   - Excel Export (ClosedXML)|   |  - InvoiceService         |  |
|  +-----------------------------+   +-------------+-------------+  |
+--------------------------------------------------|----------------+
                                                   | Microsoft.Data.SqlClient
                                                   | (Trusted_Connection=True)
                                                   v
                                   +-------------------------------+
                                   | Local SQL Server Express      |
                                   | (e.g., .\SQLEXPRESS)          |
                                   |                               |
                                   | [Holoo1]  <-- NEVER TOUCHED   |
                                   | [Hesabdar_Temp_a1b2c3] <-- RO |
                                   +-------------------------------+
```

## 2. Why This Architecture?
- **Native SQL Server Reliability:** `Microsoft.Data.SqlClient` communicates directly with SQL Server Express over Named Pipes / Shared Memory / TCP without ODBC driver headaches.
- **Zero Server / 100% Privacy:** Sensitive financial data never leaves the local PC.
- **One-Click Portability:** WebView2 is pre-installed on Windows 10/11. Static React assets (`dist/`) are embedded into the `.NET 8` executable (or served from embedded resources), resulting in a single portable `Hesabdar.exe`.
- **Pixel-Perfect Print & PDF:** HTML/CSS `@media print` rendered inside Chromium (WebView2) provides far cleaner Persian RTL typography, table borders, and multi-page headers/footers than legacy desktop reporting engines.

---

## 3. Repository Directory Structure

```text
Hesabdar/
├── AGENTS.md
├── README.md
├── .gitignore
├── .github/
│   └── workflows/
│       └── build-release.yml          # Builds & attaches Hesabdar.exe on Windows runner
├── docs/
│   ├── ARCHITECTURE.md
│   ├── REQUIREMENTS.md
│   ├── HOLOO_SCHEMA.md
│   ├── UI_GUIDELINES.md
│   └── ROADMAP.md
└── src/
    ├── Hesabdar.Desktop/              # .NET 8 Windows Desktop + Local API
    │   ├── Hesabdar.Desktop.csproj
    │   ├── Program.cs                 # App entry point, Kestrel host + WinForms WebView2
    │   ├── MainForm.cs                # WebView2 host, drag-drop bridge, native file dialog
    │   ├── Api/
    │   │   ├── BackupEndpoints.cs
    │   │   ├── SchemaEndpoints.cs
    │   │   ├── LedgerEndpoints.cs
    │   │   └── InvoiceEndpoints.cs
    │   ├── Services/
    │   │   ├── SqlInstanceDiscovery.cs
    │   │   ├── BackupRestoreService.cs
    │   │   ├── SchemaInspectorService.cs
    │   │   ├── LedgerService.cs
    │   │   ├── InvoiceService.cs
    │   │   └── ExcelExportService.cs
    │   ├── Models/
    │   └── Utils/
    │       ├── PersianTextHelper.cs   # Windows-1256 / Arabic Ye-Ke normalization
    │       └── NumberToPersianWords.cs
    └── Hesabdar.Web/                  # React + Vite + TypeScript + Tailwind
        ├── package.json
        ├── vite.config.ts
        ├── tailwind.config.ts
        ├── public/
        │   └── fonts/                 # Bundled Vazirmatn woff2 (offline-first)
        └── src/
            ├── api/                   # Typed fetch client to local Kestrel API
            ├── components/            # Shared UI, JalaliDatePicker, PrintLayout
            ├── features/
            │   ├── loader/            # Drag-drop .bak + SQL Server instance selector
            │   ├── inspector/         # Schema & table viewer + JSON schema exporter
            │   ├── ledger/            # دفتر معین / صورتحساب اشخاص
            │   └── invoices/          # فاکتور فروش کالا و خدمات
            └── utils/                 # Persian digits, currency formatting, words
```

---

## 4. Safe `.bak` Restore Engine Lifecycle

1. **Instance Discovery (`SqlInstanceDiscovery`):**
   - Probe candidate instances in order: `.\SQLEXPRESS`, `.\HOLOO`, `(local)`, `localhost\SQLEXPRESS`, `(localdb)\MSSQLLocalDB`.
   - Also allow manual override in UI settings (server name + optional SQL username/password).
2. **Backup Inspection:**
   - User selects or drops a `.bak` file (note: Holoo backups like `AutoHoloo1` may have **no file extension** — accept any file, not just `*.bak`!).
   - Run `RESTORE HEADERONLY FROM DISK = @bakPath` to read database name, backup date, and SQL Server version.
   - Run `RESTORE FILELISTONLY FROM DISK = @bakPath` to extract logical data/log file names (e.g., `Holoo_Data`, `Holoo_Log`).
3. **Isolated Restore:**
   - Generate temp DB name: `Hesabdar_Temp_<8-char-hex>`.
   - Create temp directory: `%TEMP%\Hesabdar\<dbName>\` (ensure SQL Server service account has write access, or fall back to SQL Server's default data directory `SERVERPROPERTY('InstanceDefaultDataPath')` which SQL Server is guaranteed to have permissions to write!).
   - **Important Windows Permission Tip:** The SQL Server service (`NT SERVICE\MSSQL$SQLEXPRESS`) often cannot read files from `C:\Users\<User>\Desktop` or write to `%TEMP%`.
     - **Solution:** Copy the `.bak` file to a staging folder or `InstanceDefaultBackupPath` / `C:\ProgramData\Hesabdar\Temp\` (granting read/write to `Users` and `MSSQL$SQLEXPRESS`), and place restored `.mdf`/`.ldf` inside `InstanceDefaultDataPath` with unique filenames `Hesabdar_Temp_<id>.mdf` and `.ldf`.
   - Execute:
     ```sql
     RESTORE DATABASE [Hesabdar_Temp_xxxx]
     FROM DISK = @stagedBakPath
     WITH
       MOVE @logicalDataName TO @targetMdfPath,
       MOVE @logicalLogName TO @targetLdfPath,
       RECOVERY,
       REPLACE;
     ALTER DATABASE [Hesabdar_Temp_xxxx] SET READ_ONLY WITH ROLLBACK IMMEDIATE;
     ```
4. **Cleanup:**
   - On loading a new backup or closing `MainForm`:
     ```sql
     ALTER DATABASE [Hesabdar_Temp_xxxx] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
     DROP DATABASE [Hesabdar_Temp_xxxx];
     ```
   - Delete any staged backup copy from `C:\ProgramData\Hesabdar\Temp\`.
   - On startup, sweep any orphaned `Hesabdar_Temp_*` databases left over from an unexpected crash.

---

## 5. Security & IPC Model
- Kestrel listens exclusively on `127.0.0.1` on an OS-assigned ephemeral port (`port = 0`).
- A cryptographically random 32-byte session token is generated on startup.
- Every API request requires `X-Hesabdar-Token: <token>`.
- Native file selection uses WinForms `OpenFileDialog` exposed via a lightweight endpoint (`POST /api/system/pick-backup-file`) so the backend gets the real local file path directly without uploading multi-hundred-MB `.bak` files over HTTP.
