using ClosedXML.Excel;

namespace Hesabdar;

static class LedgerExcel
{
    public static void Save(string path, LedgerReport report, LedgerFilter filter)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("حساب معین");
        sheet.RightToLeft = true;
        sheet.Style.Font.FontName = "Tahoma";
        sheet.Style.Font.FontSize = 10;
        double[] widths = [8, 17, 15, 50, 19, 19, 20, 7];
        for (int i = 0; i < widths.Length; i++) sheet.Column(i + 1).Width = widths[i];
        int row = 1;
        void Band(string text)
        {
            var range = sheet.Range(row, 1, row, 8).Merge();
            range.FirstCell().Value = text;
            range.Style.Font.Bold = true;
            range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            sheet.Row(row++).Height = 23;
        }
        Band(report.Company + "   |   حساب معین");
        Band($"صورتحساب {report.Name}   •   کد {report.Code}   •   {report.Range}   •   تنظیم {report.Printed}");
        if (report.Contact != "") Band(report.Contact);
        foreach (var warning in report.Warnings) Band(warning);
        string[] titles = ["ردیف", "شماره ثبت سند", "تاریخ", "شرح", "بدهکار", "بستانکار", "باقیمانده", "تش"];
        for (int i = 0; i < titles.Length; i++) sheet.Cell(row, i + 1).Value = titles[i];
        var heading = sheet.Range(row, 1, row, 8);
        heading.Style.Fill.BackgroundColor = XLColor.FromHtml("#312E81");
        heading.Style.Font.FontColor = XLColor.White;
        heading.Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(row);
        int start = row++;
        void Add(LedgerRow line)
        {
            if (line.Index > 0) sheet.Cell(row, 1).Value = line.Index;
            sheet.Cell(row, 2).Value = line.Number;
            sheet.Cell(row, 3).Value = line.Date;
            sheet.Cell(row, 4).Value = line.Description;
            sheet.Cell(row, 4).Style.Alignment.WrapText = true;
            sheet.Cell(row, 5).Value = line.Debit;
            sheet.Cell(row, 6).Value = line.Credit;
            sheet.Cell(row, 7).Value = Math.Abs(line.Balance);
            sheet.Cell(row, 8).Value = line.Status;
            var amounts = sheet.Range(row, 5, row, 7);
            amounts.Style.NumberFormat.Format = line.Debit % 1 == 0 && line.Credit % 1 == 0 && line.Balance % 1 == 0
                ? "#,##0" : "#,##0.########";
            if (filter.CenterNumbers) amounts.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            if (line.Index == 0)
            {
                var band = sheet.Range(row, 1, row, 8);
                band.Style.Fill.BackgroundColor = XLColor.FromHtml("#E0E7FF");
                band.Style.Font.Bold = true;
            }
            row++;
        }
        if (!filter.OmitCarry && !filter.HideTotals && filter.Mode != "all") Add(report.Opening);
        foreach (var line in report.Rows) Add(line);
        if (!filter.HideTotals) Add(report.Totals);
        sheet.Range(start, 1, row - 1, 8).Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        if (!filter.HideTotals) Band(report.Words);
        workbook.SaveAs(path);
    }
}
