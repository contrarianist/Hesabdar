# Holoo SQL Server Database Schema Reference

This reference documents the schema elements directly observed in the attached `AutoHoloo1` backup file (Holoo Apex / SQL Server Express) and known Holoo accounting database conventions.

> **Important:** Exact column names for voucher/journal tables (`SANAD` / `S_DATA` / `S_HEADER`) and company profile tables (`MSETUP` / `MSETUP2`) vary slightly between Holoo editions. Always validate against the **Schema Inspector JSON Report** generated in Phase 1 before finalizing Phase 2 & 3 SQL queries.

---

## 1. Backup Metadata (Observed in `AutoHoloo1`)
- **Database Name:** `Holoo1`
- **SQL Server Instance:** `SQLEXPRESS`
- **Logical Files:**
  - Data: `Holoo_Data` (`...\Holoo_Data.MDF`)
  - Log: `Holoo_Log` (`...\Holoo_log.ldf`)
- **Backup Format:** Microsoft SQL Server MTF (`.bak`, stored without extension as `AutoHoloo1`)

---

## 2. Core Tables Observed

| Table Name | Role | Key Observed Columns |
| :--- | :--- | :--- |
| `CUSTOMER` | Parties / Accounts (طرف حساب‌ها) | `C_Code`, `C_Name` (plus phone, mobile, address, economic/national code, group code) |
| `FACTURE` | Invoice Headers (سربرگ فاکتورها) | `Fac_Code`, `Fac_Type`, `Fac_Code_C`, `Fac_Date`, `Fac_Time`, `C_Code`, `Sum_Price`, `Fac_Comment`, `Sanad_Code`, `Delete`, `VasetehCode`, `VasetehPrice`, `Takhfif`, `Sum_Levy`, `Sum_Scot`, `Naghd_Moddat`, `Card`, `FTaxId`, `SerialFact`, `Kind_Vat`, `Creation_Date`, `UserCode` |
| `FACTART` | Invoice Line Items (اقلام فاکتور) | `Fac_Code`, `Fac_Type`, `A_Code`, `A_Index`, `Few_Article`, `Few_Article2`, `Price_BS`, `Price_BS2`, `Buy_Price`, `FacArtic_Comment`, `VahedCode`, `VahedFew`, `DarsadPorsant`, `DarsadTakhfif`, `SumTakhfifSatri_P`, `Levy`, `Scot`, `Sel_Price` |
| `ARTICLE` | Products & Services (کالا و خدمات) | `A_Code`, `A_Code_C`, `A_Name`, `Model`, `Exist`, `Buy_Price`, `Sel_Price`, `VahedCode`, `M_GroupCode`, `S_GroupCode`, `Is_Khadamat`, `Include_Tax`, `Levy`, `Scot` |
| `M_GROUP` / `S_GROUP` | Main & Sub Product Groups | `M_GroupCode`, `M_GroupName`, `S_GroupCode`, `S_GroupName` |
| `ACOUND_C` / `ACOUND_N` | Chart of Accounts (سرفصل‌ها / کل و معین) | `Col_Code`, `Moien_Code`, `Tafzili_Code`, `Sarfasl_Code`, `Sarfasl_Name`, `Mandeh` |
| `SANAD` / Ledger Lines | Accounting Vouchers (اسناد حسابداری) | Observed line fields: `Sanad_Code`, `Sanad_Date`, `Sanad_Comment`, `Bed`, `Bes`, `Show_Daftar`, `Joze`, `Type_Line`, `Comment_Line`, `Date_Line`, `Number_Line`, `IsCMS` *(verify exact table names via Phase 1 Schema Inspector)* |
| `CHECK` / `CHK_AVAL` | Cheques (چک‌های دریافتی/پرداختی) | Cheque numbers, due dates, amounts, statuses |
| `MSETUP` / `MSETUP2` | Company Profile & Fiscal Settings | Seller name, address, phone, economic code, postal code, fiscal year dates |

---

## 3. Holoo-Specific Data Nuances

### 3.1 Persian Character Encoding (`Windows-1256` / Legacy Collation)
- Many older Holoo databases use `varchar` columns with `Arabic_CI_AS` or `Persian_100_CI_AS` collations.
- `Microsoft.Data.SqlClient` generally decodes `varchar` using the database/column collation automatically into .NET UTF-16 `string`.
- **Watch out for:**
  - Mixed Arabic and Persian characters: `ي` (`U+064A`) vs `ی` (`U+06CC`) and `ك` (`U+0643`) vs `ک` (`U+06A9`).
  - Always normalize search terms on both sides (or apply `REPLACE(REPLACE(col, N'ي', N'ی'), N'ك', N'ک')` in SQL / normalize in C#).
  - If any legacy Holoo string comes back with mojibake (`Ø§...` or `???`), verify the column collation in Schema Inspector and apply explicit `Encoding.GetEncoding(1256)` conversion only where needed.

### 3.2 Jalali Dates in Holoo
- Holoo stores Jalali dates as `varchar(10)` or `char(10)` strings in **`YYYY/MM/DD`** format (e.g., `1393/05/25`, `1405/10/08`) or occasionally `smalldatetime` in newer columns.
- Because `YYYY/MM/DD` is zero-padded, lexicographical string comparison (`>= '1393/01/01' AND <= '1393/12/29'`) works reliably, **provided** both endpoints are zero-padded to 10 characters.

### 3.3 Invoice Types (`Fac_Type`)
In Holoo, `Fac_Type` is typically a single-letter code (verify exact values in Schema Inspector):
- `'F'` = فروش (Sales)
- `'K'` = خرید (Purchase)
- `'P'` = پیش‌فاکتور (Proforma)
- `'R'` / `'B'` = برگشت از فروش / خرید (Returns)
- Voided invoices are typically flagged via `Delete = 1` or `Fac_State`.

### 3.4 Running Balance & Bed/Bes Logic (دفتر معین)
- Each ledger row has `Bed` (بدهکار / Debit) and `Bes` (بستانکار / Credit).
- Running net balance: `running += (Bed - Bes)`.
- Display:
  - If `running > 0`: `باقیمانده = running`, `تش = "بد"` (Debit balance).
  - If `running < 0`: `باقیمانده = Math.Abs(running)`, `تش = "بس"` (Credit balance).
  - If `running == 0`: `باقیمانده = 0`, `تش = "---"`.
- When filtering by a start date (`از تاریخ`), calculate the opening carried-forward balance (`مانده از قبل`) from all prior entries `< startDate` (unless `بدون احتساب سطر منقول` is checked).
