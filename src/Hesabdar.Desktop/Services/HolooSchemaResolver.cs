using static Hesabdar.HolooSchemaResolver;

namespace Hesabdar;

sealed class LedgerException(string message) : Exception(message);

// Only inspector-provided identifiers enter SQL. Alias order expresses preference.
sealed class HolooTable(Table table)
{
    static string Quote(string value) => "[" + value.Replace("]", "]]") + "]";
    internal static string Key(string value) => value.Replace("_", "").ToUpperInvariant();
    public long Rows => table.Rows;
    public string Name => Key(table.Name);
    public string Sql => $"{Quote(table.Schema)}.{Quote(table.Name)}";
    readonly Dictionary<string, string> columns = table.Columns.GroupBy(c => Key(c.Name))
        .ToDictionary(g => g.Key, g => Quote(g.First().Name));

    public string? Find(string aliases)
    {
        if (aliases is Composite or CompositeBed or CompositeBes)
        {
            var suffix = aliases[Composite.Length..];
            string[] parts = ["Col_Code", "Moien_Code", "Tafzili_Code"];
            var fields = parts.Select(part => Find(part + suffix)).ToArray();
            if (fields.Contains(null)) return null;
            return string.Join(" + ", fields.Select(field => $"LTRIM(RTRIM(CONVERT(nvarchar(128),{field})))"));
        }
        return aliases.Split(' ').Select(key => columns.GetValueOrDefault(Key(key))).FirstOrDefault(name => name != null);
    }
    public bool Has(params string[] fields) => fields.All(field => Find(field) != null);
    public string Select(params string[] fields) => string.Join(", ", fields.Select(field => Find(field) ?? "NULL"));
}

sealed class HolooSchemaResolver(IEnumerable<Table> tables)
{
    public const string CustomerCode = "C_Code CustomerCode PartyCode";
    public const string CustomerName = "C_Name CustomerName PartyName";
    public const string Account = "Sarfasl_Code SarfaslCode_C AccountCode";
    public const string Composite = "$Composite";
    public const string CompositeBed = Composite + "_Bed";
    public const string CompositeBes = Composite + "_Bes";
    public const string DetailAccount = "Tafzili_Code Tafsili_Code";
    public const string GroupCode = "C_GroupCode C_GCode C_Group CustomerGroupCode Group_Code G_Code CG_Code C_Group_Code_C GroupId";
    public const string BrokerCode = "VasetehCode VaseteCode V_Code BrokerCode MarketerCode";
    public const string Voucher = "Sanad_Code SanadNo VoucherCode DocumentCode";
    public const string Debit = "Bed Bedehkar Debit";
    public const string Credit = "Bes Bestankar Bostankar Credit";
    public const string Date = "Sanad_Date VoucherDate DocumentDate Date_Line S_Date Date";
    public const string Registration = "RegisterNo RegNo Sabt_Code Sanad_Sabt Sanad_RegCode Number_Sabt Sanad_RegNo SabtNo RegisterCode";
    public const string FixedNumber = "FixedCode FixedNo Sanad_Code_C Sanad_FixedCode Sabt_Sabet Sanad_Sabet";
    public const string Draft = "IsTemp Temporary IsTemporary IsMovaghat TempSanad Movaghat IsDraft";
    public const string Invoice = "Fac_Code FactorCode InvoiceCode";
    public const string Kind = "Fac_Type FactorType InvoiceType";
    public const string Article = "A_Code ArticleCode ProductCode";
    public const string Voided = "Delete Deleted IsDeleted IsVoid Cancelled IsCancelled Ebtal";
    public static readonly (string Key, string Aliases)[] ProfileFields = [
        ("company", "CompanyName CoName ShopName StoreName SellerName NameCompany FirmName CompName"),
        ("year", "FiscalYear FinancialYear MaliYear YearMali")
    ];

    readonly HolooTable[] all = tables.Select(t => new HolooTable(t)).ToArray();
    HolooTable? Named(string names, params string[] fields) =>
        names.Split(' ').SelectMany(name => all.Where(t => t.Name == HolooTable.Key(name)))
            .FirstOrDefault(t => t.Has(fields));

    public HolooTable Customers => Named("CUSTOMER CUSTOMERS PARTY", CustomerCode + " Code", CustomerName + " Name")
        ?? throw new LedgerException("جدول اشخاص یا ستون‌های نام و کد شناسایی نشد. ساختار دیتابیس را بررسی کنید.");
    public HolooTable? CustomerAccounts => Named("CustomerSarfasl", "CustCode");
    public HolooTable? Groups => Named("CUSTOMERGROUP C_GROUP CUSTOMERGROUPS", GroupCode + " Code");
    public HolooTable? Brokers => Named("VASETEH VASETE BROKER MARKETER", BrokerCode + " C_Code Code");
    public HolooTable? Invoices => Named("FACTURE FACTOR INVOICE", Invoice);
    public HolooTable? Items => Named("FACTART FACTUREDETAIL INVOICEITEMS", Invoice);
    public HolooTable? Units => Named("VAHED VAHEDHA UNIT UNITS", "VahedCode UnitCode V_Code Code");
    public HolooTable? Articles => Named("ARTICLE PRODUCT", Article);
    public IEnumerable<HolooTable> Profiles => all.Where(t => t.Name.StartsWith("MSETUP", StringComparison.Ordinal))
        .Concat(all.Where(t => t.Name == "COMPNAME"));

    public HolooTable Lines
    {
        get
        {
            string[] known = ["SDATA", "SANAD", "SANADITEM", "SANADD", "SANADL", "SANADB", "SANADS",
                "SSANAD", "SANADDETAIL", "SANADSUB", "SITEM", "ACOUNTS", "SANADDATA", "SANADLINE", "SDETAIL", "VOUCHERLINES"];
            string[] signature = ["Show_Daftar", "Comment_Line", "Type_Line", "Joze", "Number_Line"];
            return all.Where(t => t.Name is not ("ARZLIST" or "CUSAVAL" or "CHKAVAL")
                    && !t.Name.StartsWith("TMP", StringComparison.Ordinal)
                    && !t.Name.EndsWith("AVAL", StringComparison.Ordinal)
                    && !t.Name.EndsWith("BKUP", StringComparison.Ordinal))
                .Where(t => t.Has(Voucher, Debit, Credit) && (t.Has(CustomerCode) || t.Has(Account) || t.Has(Composite)))
                .OrderByDescending(t => t.Rows > 0)
                .ThenByDescending(t => signature.Count(field => t.Has(field)))
                .ThenByDescending(t => known.Contains(t.Name))
                .ThenBy(t => t.Sql, StringComparer.Ordinal)
                .FirstOrDefault() ?? throw new LedgerException("جدول ردیف‌های سند شناسایی نشد. گزارش ساختار را بررسی کنید.");
        }
    }

    public HolooTable? Header(HolooTable lines) =>
        all.Where(t => t != lines && t.Has(Voucher) && !t.Has(Debit, Credit))
           .Where(t => t.Name is "SHEADER" or "SANAD" or "SANADHEADER" or "SANADH" or "SHEAD" or "SANADHEAD" or "VOUCHERHEADER"
                    || t.Name.StartsWith("SANAD") && t.Has(Date))
           .OrderByDescending(t => t.Has(Date)).FirstOrDefault();
}
