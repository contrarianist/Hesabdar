using System.Globalization;
using System.Text.RegularExpressions;

namespace Hesabdar;

record LedgerFilter(string CustomerCode = "", string GroupCode = "", string Mode = "all", string From = "",
    string To = "", string BrokerCode = "", string Sort = "date", int RowsPerPage = 30,
    bool ExcludeDrafts = false, bool FixedNumbers = false, bool LineComments = true, bool HeaderComments = false,
    bool NetAmount = false, bool HideHeader = false, bool InvoiceComments = false, bool TaxId = false,
    bool IncludeVoided = false, bool OnlyVoided = false, bool Expand = false, bool HideTotals = false,
    bool OmitCarry = false, bool CenterNumbers = false);

record LedgerRow(int Index, string Number, string Date, string Description, decimal Debit, decimal Credit, decimal Balance)
{
    public string Status => Balance > 0 ? "بد" : Balance < 0 ? "بس" : "---";
}

record LedgerReport(string Company, string Name, string Code, string Contact, string Range, string Printed,
    LedgerRow Opening, List<LedgerRow> Rows, LedgerRow Totals, string Words, List<string> Warnings);

sealed class LedgerService(SchemaInspector inspector)
{
    readonly LedgerRepository repository = new(inspector);
    List<Party>? customers;
    async Task<List<Party>> Parties() => customers ??= await repository.Customers();

    public static string Normalize(string s) => s.Trim().Replace('ي', 'ی').Replace('ك', 'ک');
    static string Digits(string s) => string.Concat(s.Select(c => c is >= '۰' and <= '۹' ? (char)('0' + c - '۰') :
        c is >= '٠' and <= '٩' ? (char)('0' + c - '٠') : c));

    internal static string SearchKey(string text) => string.Concat(Digits(Normalize(text)).ToUpperInvariant()
        .Where(c => !char.IsWhiteSpace(c) && c != '\u200c'));
    static int Rank(string text, string query)
    {
        if (query.Length == 0) return 1;
        var key = SearchKey(text);
        if (key == query) return 0;
        if (key.StartsWith(query, StringComparison.Ordinal)) return 1;
        if (key.Contains(query, StringComparison.Ordinal)) return 2;
        int i = 0;
        foreach (var c in key)
            if (query[i] == c && ++i == query.Length) return 3;
        return 4;
    }

    public async Task<Choice[]> Customers(string? q)
    {
        var term = SearchKey(q ?? "");
        return (await Parties()).Select(p => (p, score: Math.Min(Rank(p.Code, term), Rank(p.Name, term))))
            .Where(x => x.score < 4).OrderBy(x => x.score).ThenBy(x => x.p.Name)
            .Take(100).Select(x => new Choice(x.p.Code, x.p.Name)).ToArray();
    }

    public async Task<Choice[]> Choices(bool brokers)
    {
        var parties = await Parties();
        var choices = await repository.Choices(brokers);
        var names = parties.ToLookup(p => p.Code);
        if (brokers) choices.AddRange(parties.Where(p => p.Broker).Select(p => new Choice(p.Code, p.Name)));
        else choices.AddRange(parties.Select(p => new Choice(p.Group, "")));
        return choices.Where(c => c.Code != "").GroupBy(c => c.Code)
            .Select(g => new Choice(g.Key, g.FirstOrDefault(c => c.Name != "")?.Name ??
                (brokers ? names[g.Key].FirstOrDefault()?.Name : null) ?? g.Key)).OrderBy(c => c.Name).ToArray();
    }

    public static string Jalali(DateTime date)
    {
        var pc = new PersianCalendar();
        return FormattableString.Invariant($"{pc.GetYear(date):0000}/{pc.GetMonth(date):00}/{pc.GetDayOfMonth(date):00}");
    }

    internal static string DateKey(string text)
    {
        var s = Digits(text).Replace('-', '/');
        if (Regex.IsMatch(s, @"^[0-9]{8}$")) s = s.Insert(6, "/").Insert(4, "/");
        if (Regex.IsMatch(s, @"^[0-9]{4}/[0-9]{1,2}/[0-9]{1,2}$"))
        {
            var parts = s.Split('/').Select(int.Parse).ToArray();
            try { return Jalali(new PersianCalendar().ToDateTime(parts[0], parts[1], parts[2], 0, 0, 0, 0)); }
            catch (ArgumentOutOfRangeException) { }
        }
        throw new LedgerException("تاریخ شمسی نامعتبر است. قالب درست ۱۴۰۳/۰۱/۰۱ است.");
    }

    internal static string NumericKey(string value) => decimal.TryParse(Digits(value), NumberStyles.None, CultureInfo.InvariantCulture,
        out var n) ? n.ToString("00000000000000000000000000000", CultureInfo.InvariantCulture) : value;

    public async Task<LedgerReport> Report(LedgerFilter f)
    {
        if (string.IsNullOrEmpty(f.CustomerCode) == string.IsNullOrEmpty(f.GroupCode))
            throw new LedgerException("یک شخص یا یک گروه را انتخاب کنید.");
        var group = !string.IsNullOrEmpty(f.GroupCode);
        var selected = (await Parties()).Where(p => group ? p.Group == f.GroupCode : p.Code == f.CustomerCode).ToList();
        if (selected.Count == 0 || !group && selected.Count != 1)
            throw new LedgerException("شخص یا گروه انتخابی در این نسخه پیدا نشد یا کد شخص تکراری است.");
        var party = selected[0];
        var name = group ? "گروه " + (await Choices(false)).First(c => c.Code == f.GroupCode).Name : party.Name;
        var contact = group ? "" : string.Join(" • ", new[] { party.Phone, party.Mobile, party.Address }.Where(s => s != ""));
        var warnings = new List<string>();
        var (rows, bills, items) = await repository.Entries(selected, f, warnings);
        return Calculate(f, selected, rows, bills, items, warnings, inspector.Company, name, contact);
    }

    internal static LedgerReport Calculate(LedgerFilter f, List<Party> parties, List<Posting> entries, List<Bill> bills,
        List<Item> items, List<string> warnings, string company, string name, string contact)
    {
        if (f.Mode is not ("all" or "day" or "dates" or "documents") || f.Sort is not ("date" or "voucher" or "registration")
            || f.RowsPerPage is < 1 or > 100)
            throw new LedgerException("محدوده، ترتیب یا تعداد سطرهای گزارش نامعتبر است.");
        bool docs = f.Mode == "documents";
        string Bound(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) throw new LedgerException("محدودهٔ گزارش را کامل کنید.");
            if (!docs) return DateKey(s);
            if (!Regex.IsMatch(Digits(s), "^[0-9]{1,28}$")) throw new LedgerException("شماره سند باید عددی باشد.");
            return Digits(s);
        }
        var from = f.Mode == "all" ? "" : Bound(f.From);
        var to = f.Mode is "all" or "day" ? from : Bound(f.To);
        var range = f.Mode switch
        {
            "day" => "در تاریخ " + from,
            "dates" => $"از تاریخ {from} تا {to}",
            "documents" => $"از سند {from} تا {to}",
            _ => "کل حساب"
        };
        if (docs) { from = NumericKey(from); to = NumericKey(to); }
        if (string.CompareOrdinal(from, to) > 0) throw new LedgerException("ابتدای محدوده از پایان آن بزرگ‌تر است.");

        if (parties.Select(p => p.Code).Distinct().Count() != parties.Count)
            throw new LedgerException("کد شخص در گروه یکتا نیست.");
        var partyNames = parties.ToDictionary(p => p.Code, p => p.Name);
        var invoices = bills.Where(b => b.Voucher != "").ToLookup(b => b.Voucher);
        var unlinked = bills.Where(b => b.Voucher == "" && b.Number != "").ToLookup(b => b.Number);
        var ambiguous = bills.GroupBy(b => b.Number).Where(g => g.Select(b => b.Kind).Distinct().Count() > 1)
            .Select(g => g.Key).ToHashSet();
        if (items.RemoveAll(i => i.Kind == "" && ambiguous.Contains(i.Number)) > 0)
            warnings.Add("اقلام بدون نوع فاکتور با شماره مشترک نمایش داده نشدند.");
        var products = items.ToLookup(i => i.Number);
        var filtered = new List<(Posting Line, string Number, string Date, string Description)>();
        decimal initialDebit = 0, initialCredit = 0;
        foreach (var p in entries)
        {
            if (f.ExcludeDrafts && p.Draft) continue;
            var date = DateKey(p.Date);
            var number = f.FixedNumbers && p.Fixed != "" ? p.Fixed : p.Voucher;
            var key = docs ? NumericKey(number) : date;
            if (to != "" && string.CompareOrdinal(key, to) > 0) continue;
            var related = invoices[p.Voucher].Concat(unlinked[p.Invoice])
                .Where(b => (b.Party == "" || b.Party == p.Party) && (p.Invoice == "" || b.Number == p.Invoice)
                    && (p.Kind == "" || b.Kind == "" || b.Kind == p.Kind)).ToList();
            var included = related.Where(b => (f.OnlyVoided ? b.Void : f.IncludeVoided || !b.Void)
                && (f.BrokerCode == "" || b.Broker == f.BrokerCode || b.Broker == "" && p.Broker == f.BrokerCode)).ToList();
            if (included.Count > 0 && included.Count != related.Count)
                throw new LedgerException("ردیف سند به چند فاکتور با وضعیت یا واسطه متفاوت مرتبط است؛ تفکیک مبلغ ممکن نیست.");
            if (included.Count == 0 && (related.Count > 0 || f.OnlyVoided || f.BrokerCode != "" && f.BrokerCode != p.Broker)) continue;
            if (string.CompareOrdinal(key, from) < 0)
            {
                if (!f.OmitCarry) { initialDebit += p.Debit; initialCredit += p.Credit; }
                continue;
            }
            var detail = new List<string>();
            if (f.GroupCode != "") detail.Add(partyNames[p.Party]);
            if (f.LineComments) detail.Add(p.Comment);
            if (f.HeaderComments) detail.Add(p.Description);
            if (p.Reference != "") detail.Add("پیگیری " + p.Reference);
            if (f.Expand)
            {
                detail.Add("سند " + p.Voucher);
                if (p.LineType != "") detail.Add("نوع " + p.LineType);
                if (p.Joze != "") detail.Add("جزء " + p.Joze);
                if (p.Cms != "") detail.Add("CMS " + p.Cms);
            }
            foreach (var bill in included)
            {
                detail.Add($"فاکتور {bill.Kind} {bill.Number}" + (bill.Void ? " (ابطالی)" : ""));
                if (f.InvoiceComments) detail.Add(bill.Comment);
                if (f.TaxId && bill.Tax != "") detail.Add("مالیاتی " + bill.Tax);
                // Invoice details are annotations. Only voucher postings move the balance.
                if (f.NetAmount && bill.Net != null) detail.Add(FormattableString.Invariant($"خالص {bill.Net:#,0.##} ریال"));
                if (f.Expand)
                    foreach (var item in products[bill.Number].Where(i => i.Kind == "" || bill.Kind == "" || i.Kind == bill.Kind)
                        .OrderBy(i => NumericKey(i.Order)))
                        detail.Add($"{item.Article} {item.Name} × {item.Quantity} {item.Price} {item.Comment}".Trim());
            }
            filtered.Add((p, number, date, Normalize(string.Join(" • ", detail.Where(t => t != "")))));
        }
        var balance = initialDebit - initialCredit;
        var opening = new LedgerRow(0, "", "", "مانده از قبل", initialDebit, initialCredit, balance);
        var result = new List<LedgerRow>();
        foreach (var row in filtered.OrderBy(r => f.Sort switch
        {
            "voucher" => NumericKey(r.Number),
            "registration" => NumericKey(r.Line.Registration == "" ? r.Line.Voucher : r.Line.Registration),
            _ => r.Date
        }, StringComparer.Ordinal)
            .ThenBy(r => r.Date).ThenBy(r => NumericKey(r.Number)).ThenBy(r => NumericKey(r.Line.Order))
            .ThenBy(r => r.Line.Party).ThenBy(r => r.Line.Comment).ThenBy(r => r.Line.Debit).ThenBy(r => r.Line.Credit))
        {
            balance += row.Line.Debit - row.Line.Credit;
            result.Add(new(result.Count + 1, row.Number, row.Date, row.Description, row.Line.Debit, row.Line.Credit, balance));
        }
        var totals = new LedgerRow(0, "", "", "جمع گردش و مانده نهایی", result.Sum(r => r.Debit), result.Sum(r => r.Credit), balance);
        return new(company, name, f.GroupCode == "" ? f.CustomerCode : f.GroupCode, contact, range, Jalali(DateTime.Today),
            opening, result, totals, NumberToPersianWords.Rial(balance), warnings);
    }
}
