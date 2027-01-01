namespace Hesabdar;

sealed class LedgerException(string message) : Exception(message);

// Only inspector-provided identifiers enter SQL. Alias order expresses preference.
sealed class HolooTable(Table table)
{
    static string Quote(string value) => "[" + value.Replace("]", "]]") + "]";
    internal static string Key(string value) => value.Replace("_", "").ToUpperInvariant();
    public string Name => Key(table.Name);
    public string Sql => $"{Quote(table.Schema)}.{Quote(table.Name)}";
    readonly Dictionary<string, string> columns = table.Columns.GroupBy(c => Key(c.Name))
        .ToDictionary(g => g.Key, g => Quote(g.First().Name));

    public string? Find(string aliases) => aliases.Split(' ').Select(key => columns.GetValueOrDefault(Key(key)))
        .FirstOrDefault(name => name != null);
    public bool Has(params string[] fields) => fields.All(field => Find(field) != null);
    public string Select(params string[] fields) => string.Join(", ", fields.Select(field => Find(field) ?? "NULL"));
}

sealed class HolooSchemaResolver(IEnumerable<Table> tables)
{
    public const string CustomerCode = "C_Code CustomerCode PartyCode";
    public const string CustomerName = "C_Name CustomerName PartyName";
    public const string Account = "Sarfasl_Code SarfaslCode_C AccountCode Tafzili_Code Tafsili_Code";
    public const string GroupCode = "C_GroupCode C_GCode C_Group CustomerGroupCode Group_Code G_Code CG_Code C_Group_Code_C";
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
        ("company", "CompanyName CoName ShopName StoreName SellerName NameCompany FirmName"),
        ("year", "FiscalYear FinancialYear MaliYear YearMali")
    ];

    readonly HolooTable[] all = tables.Select(t => new HolooTable(t)).ToArray();
    HolooTable? Named(string names, params string[] fields) =>
        names.Split(' ').SelectMany(name => all.Where(t => t.Name == HolooTable.Key(name)))
            .FirstOrDefault(t => t.Has(fields));

    public HolooTable Customers => Named("CUSTOMER CUSTOMERS PARTY", CustomerCode + " Code", CustomerName + " Name")
        ?? throw new LedgerException("جدول اشخاص یا ستون‌های نام و کد شناسایی نشد. ساختار دیتابیس را بررسی کنید.");
    public HolooTable? Groups => Named("CUSTOMERGROUP C_GROUP CUSTOMERGROUPS", GroupCode + " Code");
    public HolooTable? Brokers => Named("VASETEH VASETE BROKER MARKETER", BrokerCode + " C_Code Code");
    public HolooTable? Invoices => Named("FACTURE FACTOR INVOICE", Invoice);
    public HolooTable? Items => Named("FACTART FACTUREDETAIL INVOICEITEMS", Invoice);
    public HolooTable? Units => Named("VAHED VAHEDHA UNIT UNITS", "VahedCode UnitCode V_Code Code");
    public HolooTable? Articles => Named("ARTICLE PRODUCT", Article);
    public IEnumerable<HolooTable> Profiles => all.Where(t => t.Name.StartsWith("MSETUP", StringComparison.Ordinal));

    public HolooTable Lines
    {
        get
        {
            string[] required = [Voucher, Debit, Credit, CustomerCode + " " + Account];
            var known = Named("S_DATA SANAD SANAD_DATA SANAD_DETAIL SANADLINE S_DETAIL VOUCHERLINES", required);
            if (known != null) return known;
            var candidates = all.Where(t => t.Has(required)).ToArray();
            return candidates.Length == 1 ? candidates[0] :
                throw new LedgerException("جدول ردیف‌های سند به‌طور یکتا شناسایی نشد. گزارش ساختار را بررسی کنید.");
        }
    }

    public HolooTable? Header(HolooTable lines) =>
        all.Where(t => t != lines && t.Has(Voucher) && !t.Has(Debit, Credit))
           .Where(t => t.Name is "SHEADER" or "SANAD" or "SANADHEADER" or "SANADH" or "SHEAD" or "SANADHEAD" or "VOUCHERHEADER"
                    || t.Name.StartsWith("SANAD") && t.Has(Date))
           .OrderByDescending(t => t.Has(Date)).FirstOrDefault();
}
