# Account ledger

All routes require an active backup and the existing session header. Each inspector owns its customer cache. Changing backups replaces the inspector. No connection to a live accounting database is needed.

| Route | Request |
| --- | --- |
| GET /api/ledger/customers | Optional `q` matches names or codes. The first 100 matches favor exact matches, prefixes, substrings and then ordered subsequences. |
| GET /api/ledger/groups | Group codes and names |
| GET /api/ledger/brokers | Intermediary codes and names, including codes found only on invoices |
| POST /api/ledger/report | JSON body matching LedgerFilter |
| POST /api/ledger/export/excel | Same filter body. The native save dialog returns a saved flag. |

Example report request

```json
{
  "customerCode": "00011",
  "mode": "dates",
  "from": "1402/01/01",
  "to": "1402/12/29",
  "sort": "date",
  "rowsPerPage": 30,
  "expand": true
}
```

Supply one customerCode or groupCode. Modes are all, day (from), dates and documents (inclusive from and to). Sort by date, voucher or registration. See LedgerFilter for display flags.

## Accounting and edition assumptions

- Debit increases the signed balance and credit decreases it. Totals for debit and credit cover the selected interval. The final balance includes prior eligible postings unless omitCarry is enabled. HideTotals only affects presentation.
- Net invoice amounts appear in the description. Invoice discounts and quantities never adjust the stored debit or credit. Invoice items match on both number and type when available.
- HolooSchemaResolver matches inspector metadata ignoring case and underscores. The customer key takes priority. With only a ledger account key, verify the customer account mapping before relying on figures. If the customer table lacks an account key, the report warns when it uses the party code directly.
- A false Show_Daftar suppresses the posting. Explicit draft and void flags are recognized. Textual void states are supported. Numeric Fac_State values vary by edition and require confirmation. Joze, Type_Line and IsCMS are displayed on expansion without inferring accounting effects.
- Missing optional fields may leave details blank. A missing required mapping or an ambiguous allocation between filtered invoices stops the report. Validate mappings using a schema-only JSON export and compare the selected party's opening, movements and closing balance against Holoo to the rial.

The Windows smoke project runs number, balance, mapping and workbook checks before creating a synthetic LocalDB backup. The API tests exercise both picker and drop, then lookup, filtering, expansion and export. Use only synthetic fixtures in the repository.
