using Microsoft.Data.SqlClient;
using static Hesabdar.HolooSchemaResolver;
using static Hesabdar.HolooRead;
using static Hesabdar.LedgerService;

namespace Hesabdar;

record Identity(string Name = "", string Economic = "", string National = "", string Registration = "",
    string Postal = "", string Phone = "", string Fax = "", string Address = "");
record InvoiceHeader(string Type, string Code, string Date, string Customer, string Payment, bool Voided,
    string Notes, decimal Discount, decimal Vat, decimal Levy);
record RawLine(string Type, string Code, string Index, string Product, string Name, string Unit,
    decimal Quantity, decimal Price, decimal? Discount, decimal Percent, decimal Vat, decimal Levy);

sealed class InvoiceRepository(SchemaInspector inspector)
{
    readonly HolooSchemaResolver schema = new(inspector.Tables);
    HolooTable Headers => schema.Invoices is { } h && h.Has(Kind) ? h :
        throw new LedgerException("جدول فاکتور یا ستون نوع و شمارهٔ فاکتور پیدا نشد.");
    const string Unit = "VahedCode UnitCode V_Code";
    const string Price = "Price_BS UnitPrice Price Sel_Price Buy_Price";
    const string Quantity = "Few_Article Quantity Qty";
    static string Value(SqlDataReader r, int i) => Normalize(Cell(r, i));
    static decimal? Optional(SqlDataReader r, int i) => r.IsDBNull(i) ? null : Money(r[i]);

    public async Task<Choice[]> Types()
    {
        using var db = await inspector.OpenReadOnly();
        var codes = await Read(db, Headers, [Kind], r => Cell(r, 0), distinct: true);
        return codes.Where(x => x != "").Order().Select(x => new Choice(x, InvoiceService.Label(x))).ToArray();
    }

    static string Payment(string value) => value.ToUpperInvariant() switch
    {
        "0" or "FALSE" or "CASH" or "نقدی" or "نقد" => "cash",
        "1" or "TRUE" or "CREDIT" or "غیر نقدی" or "غیرنقدی" or "نسیه" or "مدت دار" => "credit",
        _ => "unknown"
    };

    static readonly string[] Contact = [
        "EconomicCode EconomicNo EghtesadiCode CodeEghtesadi C_EconomicCode C_CodeEghtesadi C_EcoCode",
        "NationalID NationalCode MelliCode CodeMelli C_NationalID C_NationalCode C_CodeMelli",
        "RegistrationNo RegistrationNumber SabtNo ShomareSabt C_RegistrationNo C_Sabt Register_Code",
        "PostalCode PostCode CodePosti C_PostalCode C_PostCode C_CodePosti Zip_Code",
        "Phone Tel Tel1 C_Tel C_Tel1 C_Phone C_Mobile Mobile", "Fax C_Fax", "Address C_Address C_Addr"];
    static Identity Person(SqlDataReader r, int i) => new(Value(r, i), Value(r, i + 1), Value(r, i + 2), Value(r, i + 3),
        Value(r, i + 4), Value(r, i + 5), Value(r, i + 6), Value(r, i + 7));

    async Task<Identity> Seller(SqlConnection db)
    {
        string[] fields = [ProfileFields[0].Aliases, .. Contact];
        var values = Enumerable.Repeat("", fields.Length).ToArray();
        foreach (var table in schema.Profiles)
        {
            using var cmd = new SqlCommand($"SELECT TOP (1) {table.Select(fields)} FROM {table.Sql}", db);
            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
                for (int i = 0; i < values.Length; i++)
                    if (string.IsNullOrEmpty(values[i])) values[i] = Value(reader, i);
        }
        return new(values[0], values[1], values[2], values[3], values[4], values[5], values[6], values[7]);
    }

    public async Task<List<OfficialInvoice>> Find(InvoiceFilter f, string? exact = null)
    {
        using var db = await inspector.OpenReadOnly();
        var headers = await Read(db, Headers, [Kind,Invoice,"Fac_Date InvoiceDate Date",CustomerCode,
            "Naghd_Moddat PaymentType PaymentMode",Voided,"Fac_State","Fac_Comment Notes Comment",
            "Takhfif Discount","Sum_Scot SumVat Vat","Sum_Levy Levy"],
            r => new InvoiceHeader(Cell(r, 0), Cell(r, 1), Jalali(r[2]), Cell(r, 3), Payment(Value(r, 4)),
                Flag(Cell(r, 5)) || Value(r, 6).ToUpperInvariant() is "VOID" or "CANCELLED" or "ابطالی" or "باطل",
                Value(r, 7), Money(r[8]), Money(r[9]), Money(r[10])),
            exact == null ? null : Invoice, exact == null ? null : [exact]);
        var details = schema.Items ?? throw new LedgerException("جدول اقلام فاکتور پیدا نشد.");
        if (!details.Has(Quantity, Price)) throw new LedgerException("ستون تعداد یا مبلغ واحد شناسایی نشد.");
        var ambiguous = headers.GroupBy(h => h.Code).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        var selected = headers.Where(h => f.Matches(h) && (exact == null || h.Code == exact)).ToList();
        if (selected.Count == 0) return [];
        if (selected.GroupBy(h => (h.Type, h.Code)).Any(g => g.Count() > 1))
            throw new LedgerException("نوع و شماره برای تشخیص یکتای فاکتور کافی نیست.");
        var buyers = await Read(db, schema.Customers, [CustomerCode + " Code", CustomerName + " Name", .. Contact],
            r => (Code: Cell(r, 0), Info: Person(r, 1)), CustomerCode + " Code", selected.Select(h => h.Customer));
        var customers = buyers.ToLookup(b => b.Code, b => b.Info);
        Identity Buyer(InvoiceHeader h) => customers[h.Customer].SingleOrDefault() ?? new();
        selected = selected.Where(h => f.ContainsBuyer(h.Customer, Buyer(h).Name)).ToList();
        if (selected.Count == 0) return [];
        // Avoid rescanning the entire detail table for every 500 keys in broad reports.
        var codes = selected.Select(h => h.Code).ToHashSet();
        bool scan = codes.Count > 500;
        var lines = await Read(db, details, [Kind,Invoice,"A_Index RowNo LineNo",Article,
            "A_Name ArticleName FacArtic_Comment",Unit+" UnitName",Quantity,Price,
            "SumTakhfifSatri_P Takhfif Discount DiscountAmount","DarsadTakhfif DiscountPercent","Scot Vat Tax","Levy Duties"],
            r => new RawLine(Cell(r, 0), Cell(r, 1), Cell(r, 2), Cell(r, 3), Value(r, 4), Value(r, 5), Money(r[6]), Money(r[7]),
                Optional(r, 8), Money(r[9]), Money(r[10]), Money(r[11])), scan ? null : Invoice, scan ? null : codes);
        if (scan) lines.RemoveAll(l => !codes.Contains(l.Code));
        var products = new Dictionary<string, (string Name, string Unit)>();
        if (schema.Articles is { } articles)
            foreach (var p in await Read(db, articles, [Article, "A_Name ArticleName Name", Unit + " UnitName"],
                r => (Code: Cell(r, 0), Name: Value(r, 1), Unit: Value(r, 2)), Article, lines.Select(l => l.Product)))
                products.TryAdd(p.Code, (p.Name, p.Unit));
        var units = new Dictionary<string, string>();
        if (schema.Units is { } lookup)
            foreach (var u in await Read(db, lookup, [Unit + " Code", "VahedName UnitName V_Name Name Vahed"],
                r => new Choice(Cell(r, 0), Value(r, 1)))) units.TryAdd(u.Code, u.Name);
        var seller = await Seller(db);
        var byCode = lines.ToLookup(l => l.Code);
        var result = new List<OfficialInvoice>();
        foreach (var h in selected.OrderBy(h => NumericKey(h.Code)).ThenBy(h => h.Type))
        {
            var rows = new List<RawLine>();
            foreach (var line in byCode[h.Code].OrderBy(l => NumericKey(l.Index)))
            {
                if (line.Type == "" && ambiguous.Contains(h.Code))
                    throw new LedgerException("اقلام شماره مشترک بدون نوع فاکتور قابل تفکیک نیستند.");
                if (line.Type != "" && line.Type != h.Type) continue;
                var product = products.GetValueOrDefault(line.Product, (Name: "", Unit: ""));
                var unit = line.Unit == "" ? product.Unit : line.Unit;
                rows.Add(line with { Name = product.Name == "" ? line.Name : product.Name, Unit = units.GetValueOrDefault(unit, unit) });
            }
            if (f.Item != "" && !rows.Any(l => f.ContainsItem(l.Product, l.Name))) continue;
            if (rows.Count == 0) throw new LedgerException($"اقلام فاکتور {h.Type} {h.Code} پیدا نشد.");
            result.Add(InvoiceService.Calculate(h, seller, Buyer(h), rows));
        }
        return result;
    }
}
