using static Hesabdar.LedgerService;

namespace Hesabdar;

record InvoiceFilter(string FacType = "", string FromNumber = "", string ToNumber = "", string Buyer = "",
    string FromDate = "", string ToDate = "", string Item = "", string Payment = "", bool IncludeVoided = false)
{
    public bool ContainsBuyer(string code, string name) => SearchKey(code + " " + name).Contains(SearchKey(Buyer));
    public bool ContainsItem(string code, string name) => SearchKey(code + " " + name).Contains(SearchKey(Item));
    public bool Matches(InvoiceHeader h)
    {
        if (!IncludeVoided && h.Voided || FacType != "" && FacType != h.Type || Payment != "" && Payment != h.Payment) return false;
        var key = NumericKey(h.Code);
        if (FromNumber != "" && string.CompareOrdinal(key, NumericKey(FromNumber)) < 0 ||
           ToNumber != "" && string.CompareOrdinal(key, NumericKey(ToNumber)) > 0) return false;
        if (FromDate == "" && ToDate == "") return true;
        if (h.Date == "") return false;
        var date = DateKey(h.Date);
        return (FromDate == "" || string.CompareOrdinal(date, DateKey(FromDate)) >= 0)
            && (ToDate == "" || string.CompareOrdinal(date, DateKey(ToDate)) <= 0);
    }
}

record InvoiceAmounts(decimal Gross, decimal Discount, decimal Net, decimal Vat, decimal Levy)
{
    public decimal Tax => Vat + Levy;
    public decimal Total => Net + Tax;
}
record InvoiceLine(string Code, string Name, string Unit, decimal Quantity, decimal UnitPrice, InvoiceAmounts Amounts);
record InvoiceSummary(string FacType, string FacCode, string Label, string Date, string CustomerCode,
    string CustomerName, string Payment, bool Voided, InvoiceAmounts Totals);
record OfficialInvoice(InvoiceSummary Header, Identity Seller, Identity Buyer, List<InvoiceLine> Lines, string Notes, string Words);

sealed class InvoiceService(SchemaInspector inspector)
{
    readonly InvoiceRepository repository = new(inspector);
    public static string Label(string code) => code.ToUpperInvariant() switch
    {
        "F" => "فروش",
        "K" => "خرید",
        "P" => "پیش‌فاکتور",
        "R" => "برگشت از فروش",
        "B" => "برگشت از خرید",
        _ => "نوع " + code
    };
    public Task<Choice[]> Types() => repository.Types();
    public Task<List<OfficialInvoice>> Batch(InvoiceFilter f) => repository.Find(f);
    public async Task<InvoiceSummary[]> Search(InvoiceFilter f) => (await Batch(f)).Select(i => i.Header).ToArray();
    public async Task<OfficialInvoice?> Detail(string type, string code) =>
        (await repository.Find(new(FacType: type, IncludeVoided: true), code)).SingleOrDefault();

    // Header amounts are fallback totals, never added twice. Cumulative rounding preserves the last rial.
    static decimal[] Allocate(decimal[] amounts, decimal header, decimal[] weights)
    {
        if (header == 0 || amounts.Any(a => a != 0)) return amounts;
        decimal total = weights.Sum(), sum = 0, allocated = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            sum += weights[i];
            var target = i == weights.Length - 1 ? header : Math.Round(header * (total == 0 ? (i + 1m) / weights.Length : sum / total), 0, MidpointRounding.AwayFromZero);
            amounts[i] = target - allocated;
            allocated = target;
        }
        return amounts;
    }

    internal static OfficialInvoice Calculate(InvoiceHeader h, Identity company, Identity party, List<RawLine> rows)
    {
        var gross = rows.Select(l => l.Quantity * l.Price).ToArray();
        var discounts = Allocate(rows.Select((l, i) => l.Discount is decimal d && d != 0 ? d : gross[i] * l.Percent / 100).ToArray(), h.Discount, gross);
        var net = gross.Select((g, i) => g - discounts[i]).ToArray();
        var vat = Allocate(rows.Select(l => l.Vat).ToArray(), h.Vat, net);
        var levy = Allocate(rows.Select(l => l.Levy).ToArray(), h.Levy, net);
        var lines = rows.Select((l, i) => new InvoiceLine(l.Product, l.Name, l.Unit, l.Quantity, l.Price,
            new(gross[i], discounts[i], net[i], vat[i], levy[i]))).ToList();
        var totals = new InvoiceAmounts(gross.Sum(), discounts.Sum(), net.Sum(), vat.Sum(), levy.Sum());
        var summary = new InvoiceSummary(h.Type, h.Code, Label(h.Type), h.Date == "" ? "" : DateKey(h.Date), h.Customer,
            party.Name, h.Payment, h.Voided, totals);
        var purchase = h.Type.ToUpperInvariant() is "K" or "B";
        return new(summary, purchase ? party : company, purchase ? company : party, lines, h.Notes, NumberToPersianWords.Rial(totals.Total));
    }
}
