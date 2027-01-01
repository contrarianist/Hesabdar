using Microsoft.Data.SqlClient;
using System.Globalization;
using static Hesabdar.HolooSchemaResolver;

namespace Hesabdar;

record Choice(string Code, string Name);
record Party(string Code, string Name, string Account, string Group, string Phone, string Mobile, string Address, bool Broker);
record Posting(string Voucher, string Party, string Date, decimal Debit, decimal Credit, string Comment,
    string Description, string Registration, string Fixed, bool Draft, string Order, string Broker,
    string Invoice, string Kind, string Reference, string LineType, string Joze, string Cms);
record Bill(string Voucher, string Party, string Number, string Kind, string Broker, bool Void,
    string Comment, string Tax, decimal? Net);
record Item(string Number, string Kind, string Article, string Name, string Quantity, string Price, string Comment, string Order);

sealed class LedgerRepository(SchemaInspector inspector)
{
    readonly HolooSchemaResolver schema = new(inspector.Tables);
    static string Text(object value) => (Convert.ToString(value, CultureInfo.InvariantCulture) ?? "").Trim();
    static string Cell(SqlDataReader reader, int i) => Text(reader[i]);
    static bool Flag(string value) => value.ToUpperInvariant() is "TRUE" or "1" or "-1" or "Y" or "YES" or "بله";
    static string Jalali(object value) => value is DateTime date ? LedgerService.Jalali(date) : Text(value);
    static decimal Money(object value) => value == DBNull.Value ? 0 : Convert.ToDecimal(value, CultureInfo.InvariantCulture);

    // Batch foreign keys so voucher, invoice and item lookups never multiply accounting rows.
    static async Task<List<T>> Read<T>(SqlConnection connection, HolooTable table, string[] fields,
        Func<SqlDataReader, T> map, string? key = null, IEnumerable<string>? values = null, bool distinct = false)
    {
        var result = new List<T>();
        IEnumerable<string[]> batches = values == null ? [Array.Empty<string>()] :
            values.Where(v => v.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Chunk(500);
        foreach (var batch in batches)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"SELECT {(distinct ? "DISTINCT " : "")}{table.Select(fields)} FROM {table.Sql}";
            if (key != null)
            {
                var parameters = batch.Select((v, i) => cmd.Parameters.AddWithValue("@p" + i, v).ParameterName).ToArray();
                var column = table.Find(key) ?? throw new LedgerException("ستون ارتباطی پیدا نشد.");
                cmd.CommandText += $" WHERE LTRIM(RTRIM(CONVERT(nvarchar(4000),{column}))) IN ({string.Join(",", parameters)})";
            }
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync()) result.Add(map(reader));
        }
        return result;
    }

    public async Task<List<Party>> Customers()
    {
        using var db = await inspector.OpenLedger();
        return await Read(db, schema.Customers,
            [CustomerCode + " Code", CustomerName + " Name", Account, GroupCode, "C_Tel C_Tel1 C_Phone Tel Phone Tel1",
             "C_Mobile C_Mob Mobile CellPhone", "C_Address Address C_Addr", "IsVaseteh C_IsVaseteh Vaseteh IsBroker IsMarketer"],
            r => new Party(Cell(r, 0), LedgerService.Normalize(Cell(r, 1)), Cell(r, 2), Cell(r, 3), Cell(r, 4), Cell(r, 5),
                LedgerService.Normalize(Cell(r, 6)), Flag(Cell(r, 7))));
    }

    public async Task<List<Choice>> Choices(bool brokers)
    {
        using var db = await inspector.OpenLedger();
        var result = new List<Choice>();
        if ((brokers ? schema.Brokers : schema.Groups) is { } source)
        {
            string[] fields = brokers ? [BrokerCode + " C_Code Code", "VasetehName V_Name C_Name BrokerName Name"] :
                [GroupCode + " Code", "C_GroupName C_GName CG_Name GroupName G_Name Name"];
            result = await Read(db, source, fields, r => new Choice(Cell(r, 0), LedgerService.Normalize(Cell(r, 1))));
        }
        if (brokers && schema.Invoices is { } bills && bills.Has(BrokerCode))
            result.AddRange(await Read(db, bills, [BrokerCode], r => new Choice(Cell(r, 0), ""), distinct: true));
        return result;
    }

    public async Task<(List<Posting> Rows, List<Bill> Bills, List<Item> Items)> Entries(
        List<Party> parties, LedgerFilter filter, List<string> warnings)
    {
        using var db = await inspector.OpenLedger();
        var lines = schema.Lines;
        var header = schema.Header(lines);
        bool hasParty = lines.Has(CustomerCode);
        var account = hasParty ? CustomerCode : Account;
        if (!hasParty && parties.Any(p => p.Account == ""))
            warnings.Add("کد مستقل سرفصل موجود نیست. تطبیق سرفصل با کد شخص انجام شده است.");
        var keys = parties.Select(p => hasParty || p.Account == "" ? p.Code : p.Account).ToArray();
        if (keys.Distinct().Count() != keys.Length) throw new LedgerException("کد حساب تکراری است. یک شخص را انتخاب کنید.");
        var owners = keys.Zip(parties).ToDictionary(x => x.First, x => x.Second.Code);
        const string comment = "Sanad_Comment HeaderComment Description Comment";
        const string visible = "Show_Daftar ShowLedger";
        if (!lines.Has(Date) && header?.Has(Date) != true)
            throw new LedgerException("تاریخ ثبت سند در ساختار موجود پیدا نشد.");
        if (filter.ExcludeDrafts && !lines.Has(Draft) && header?.Has(Draft) != true)
            warnings.Add("ستون سند موقت شناسایی نشد.");
        if (filter.FixedNumbers && !lines.Has(FixedNumber) && header?.Has(FixedNumber) != true)
            warnings.Add("شماره ثابت موجود نیست؛ شماره سند نمایش داده می‌شود.");
        if (filter.Sort == "registration" && !lines.Has(Registration) && header?.Has(Registration) != true)
            warnings.Add("شماره ثبت مستقل موجود نیست. ترتیب شماره سند استفاده شد.");
        var data = await Read(db, lines,
            [Voucher, account, Date, Debit, Credit, "Comment_Line LineComment Detail", comment, Registration, FixedNumber,
             Draft, "Number_Line LineNo RowNo", BrokerCode, Invoice, Kind, "CheckNumber ChequeNo FishNo ReferenceNo",
             "Type_Line", "Joze", "IsCMS", visible],
            r => new
            {
                Row = new Posting(Cell(r, 0), Cell(r, 1), Jalali(r[2]), Money(r[3]), Money(r[4]), Cell(r, 5), Cell(r, 6),
                    Cell(r, 7), Cell(r, 8), Flag(Cell(r, 9)), Cell(r, 10), Cell(r, 11), Cell(r, 12), Cell(r, 13), Cell(r, 14),
                    Cell(r, 15), Cell(r, 16), Cell(r, 17)),
                Visible = r.IsDBNull(18) || Cell(r, 18).ToUpperInvariant() is not ("0" or "FALSE" or "N")
            }, account, keys);
        var postings = data.Where(d => d.Visible).Select(d => d.Row).ToList();
        if (header != null)
        {
            var headers = await Read(db, header, [Voucher, Date, comment, Registration, FixedNumber, Draft, BrokerCode],
                r => new
                {
                    Code = Cell(r, 0),
                    Date = Jalali(r[1]),
                    Text = Cell(r, 2),
                    Reg = Cell(r, 3),
                    Fixed = Cell(r, 4),
                    Draft = Flag(Cell(r, 5)),
                    Broker = Cell(r, 6)
                }, Voucher, postings.Select(p => p.Voucher));
            var byCode = headers.ToLookup(h => h.Code);
            if (byCode.Any(g => g.Count() > 1)) throw new LedgerException("شمارهٔ سند در سربرگ‌ها یکتا نیست.");
            postings = postings.Select(p =>
            {
                var h = byCode[p.Voucher].FirstOrDefault();
                return h == null ? p : p with
                {
                    Date = h.Date == "" ? p.Date : h.Date,
                    Description = h.Text == "" ? p.Description : h.Text,
                    Registration = h.Reg == "" ? p.Registration : h.Reg,
                    Fixed = h.Fixed == "" ? p.Fixed : h.Fixed,
                    Draft = h.Draft || p.Draft,
                    Broker = p.Broker == "" ? h.Broker : p.Broker
                };
            }).ToList();
        }
        postings = postings.Select(p => p with
        {
            Party = owners.TryGetValue(p.Party, out var owner) ? owner :
            throw new LedgerException("کد شخص با ردیف سند تطابق ندارد.")
        }).ToList();

        List<Bill> bills = [];
        List<Item> items = [];
        if (schema.Invoices is { } inv && (inv.Has(Voucher) || lines.Has(Invoice)))
        {
            var byVoucher = inv.Has(Voucher);
            bills = await Read(db, inv, [Voucher, CustomerCode, Invoice, Kind, BrokerCode, Voided, "Fac_State",
                "Fac_Comment InvoiceComment Comment", "FTaxId TaxID TaxNumber", "Sum_Price TotalPrice", "Takhfif Discount",
                "NetPrice NetAmount"], r => new Bill(Cell(r, 0), Cell(r, 1), Cell(r, 2), Cell(r, 3), Cell(r, 4),
                    Flag(Cell(r, 5)) || Cell(r, 6).ToUpperInvariant() is "VOID" or "CANCELLED" or "ابطالی" or "باطل",
                    Cell(r, 7), Cell(r, 8), !filter.NetAmount ? null : !r.IsDBNull(11) ? Money(r[11]) : r.IsDBNull(9) ? null : Money(r[9]) - Money(r[10])),
                byVoucher ? Voucher : Invoice, postings.Select(p => byVoucher ? p.Voucher : p.Invoice));
            if (filter.TaxId && !inv.Has("FTaxId TaxID TaxNumber"))
                warnings.Add("ستون شماره مالیاتی موجود نیست.");
            if (filter.Expand && schema.Items is { } detail)
            {
                items = await Read(db, detail, [Invoice, Kind, Article, "A_Name ArticleName", "Few_Article Quantity Qty",
                    "Price_BS UnitPrice", "FacArtic_Comment ItemComment", "A_Index RowNo"],
                    r => new Item(Cell(r, 0), Cell(r, 1), Cell(r, 2), Cell(r, 3), Cell(r, 4), Cell(r, 5), Cell(r, 6), Cell(r, 7)),
                    Invoice, bills.Select(b => b.Number));
                if (schema.Articles is { } article)
                {
                    var names = await Read(db, article, [Article, "A_Name ArticleName Name"],
                        r => new Choice(Cell(r, 0), Cell(r, 1)), Article, items.Select(i => i.Article));
                    var lookup = names.ToLookup(n => n.Code);
                    items = items.Select(i => i with { Name = lookup[i.Article].FirstOrDefault()?.Name ?? i.Name }).ToList();
                }
            }
        }
        else if (filter.Expand || filter.InvoiceComments || filter.NetAmount || filter.TaxId)
            warnings.Add("ارتباط سند و فاکتور شناسایی نشد.");
        if (filter.OnlyVoided && schema.Invoices?.Has(Voided + " Fac_State") != true)
            warnings.Add("وضعیت ابطال فاکتور شناسایی نشد.");
        if (filter.BrokerCode != "" && !lines.Has(BrokerCode) && header?.Has(BrokerCode) != true && schema.Invoices?.Has(BrokerCode) != true)
            warnings.Add("ارتباط واسطه با سند شناسایی نشد.");
        return (postings, bills, items);
    }
}
