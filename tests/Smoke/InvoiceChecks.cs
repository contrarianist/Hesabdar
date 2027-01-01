using ClosedXML.Excel;
using Hesabdar;

static class InvoiceChecks
{
    public static void Run(string root)
    {
        var header = new InvoiceHeader("F", "1", "1393/04/01", "11", "cash", false, "", 1200000, 1200000, 480000);
        var item = new RawLine("F", "1", "1", "10", "آزمایشی", "عدد", 2, 9000000, null, 0, 0, 0);
        var invoice = InvoiceService.Calculate(header, new("شرکت"), new("شخص"), [item]);
        if (invoice.Header.Totals.Total != 18480000 || invoice.Words != "هجده میلیون و چهارصد و هشتاد هزار ریال")
            throw new Exception("Header totals and Persian words mismatch");
        var split = InvoiceService.Calculate(header, new(), new(), [item, item, item]);
        if (split.Lines.Sum(l => l.Amounts.Discount) != header.Discount || split.Lines.Sum(l => l.Amounts.Tax) != 1680000)
            throw new Exception("Header allocation mismatch");
        var purchase = InvoiceService.Calculate(header with { Type = "K" }, new("خریدار"), new("فروشنده"),
            [item with { Percent = 10, Vat = 25, Levy = 5 }]);
        if (purchase.Seller.Name != "فروشنده" || purchase.Header.Totals.Total != 16200030)
            throw new Exception("Line overrides or purchase party roles failed");
        var path = Path.Combine(root, "invoice-test.xlsx");
        InvoiceExcel.Save(path, [invoice]);
        using (var book = new XLWorkbook(path))
            if (!book.Worksheet(1).RightToLeft || book.Worksheet(2).Cell("N2").GetDouble() != 18480000)
                throw new Exception("Invoice detail export mismatch");
        File.Delete(path);
    }
}
