using ClosedXML.Excel;

namespace Hesabdar;

static class InvoiceExcel
{
    static IXLWorksheet Sheet(XLWorkbook book, string title, string[] headings)
    {
        var sheet = book.AddWorksheet(title);
        sheet.RightToLeft = true;
        sheet.SheetView.FreezeRows(1);
        sheet.Style.Font.FontName = "Tahoma";
        for (int i = 0; i < headings.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = headings[i];
            sheet.Column(i + 1).Width = i == 4 ? 36 : 20;
        }
        var range = sheet.Range(1, 1, 1, headings.Length);
        range.Style.Font.Bold = true;
        range.Style.Fill.BackgroundColor = XLColor.FromHtml("#E0E7FF");
        return sheet;
    }

    static void Amounts(IXLWorksheet sheet, int row, int start, InvoiceAmounts a)
    {
        foreach (var value in new[] { a.Gross, a.Discount, a.Net, a.Vat, a.Levy, a.Total })
        {
            var cell = sheet.Cell(row, start++);
            cell.Value = value;
            cell.Style.NumberFormat.Format = value % 1 == 0 ? "#,##0" : "#,##0.########";
        }
    }

    public static void Save(string path, List<OfficialInvoice> invoices)
    {
        using var book = new XLWorkbook();
        string[] money = ["مبلغ کل", "تخفیف", "خالص", "مالیات", "عوارض", "مبلغ نهایی"];
        var summary = Sheet(book, "فاکتورها", ["نوع", "شماره", "تاریخ", "کد شخص", "طرف حساب", "پرداخت", "وضعیت", .. money]);
        var details = Sheet(book, "اقلام", ["نوع", "شماره", "ردیف", "کد کالا", "شرح کالا", "واحد", "تعداد", "قیمت واحد", .. money]);
        int n = 1, m = 1;
        foreach (var invoice in invoices)
        {
            var h = invoice.Header;
            var kind = h.Label + " (" + h.FacType + ")";
            n++;
            summary.Cell(n, 1).Value = kind;
            summary.Cell(n, 2).Value = h.FacCode;
            summary.Cell(n, 3).Value = h.Date;
            summary.Cell(n, 4).Value = h.CustomerCode;
            summary.Cell(n, 5).Value = h.CustomerName;
            summary.Cell(n, 6).Value = h.Payment switch { "cash" => "نقدی", "credit" => "غیرنقدی", _ => "نامشخص" };
            summary.Cell(n, 7).Value = h.Voided ? "ابطالی" : "عادی";
            Amounts(summary, n, 8, h.Totals);
            int i = 0;
            foreach (var l in invoice.Lines)
            {
                m++;
                details.Cell(m, 1).Value = kind;
                details.Cell(m, 2).Value = h.FacCode;
                details.Cell(m, 3).Value = ++i;
                details.Cell(m, 4).Value = l.Code;
                details.Cell(m, 5).Value = l.Name;
                details.Cell(m, 6).Value = l.Unit;
                details.Cell(m, 7).Value = l.Quantity;
                details.Cell(m, 8).Value = l.UnitPrice;
                details.Cell(m, 8).Style.NumberFormat.Format = l.UnitPrice % 1 == 0 ? "#,##0" : "#,##0.########";
                Amounts(details, m, 9, l.Amounts);
            }
        }
        book.SaveAs(path);
    }
}
