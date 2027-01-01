using ClosedXML.Excel;
using Hesabdar;

static class LedgerChecks
{
    static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }

    public static void Run(string root)
    {
        foreach (var (amount, expected) in new (long, string)[] {
            (0,"صفر"), (1000,"یک هزار"), (23005,"بیست و سه هزار و پنج"),
            (23935000,"بیست و سه میلیون و نهصد و سی و پنج هزار"),
            (2000000000,"دو میلیارد"), (3000000000001,"سه تریلیون و یک") })
            Check(NumberToPersianWords.Rial(amount) == expected + " ریال", $"Incorrect words for {amount}");

        static Table Fake(string name, params string[] fields) => new(1, "custom]", name, 0,
            fields.Select(f => new Column(f, "nvarchar", 40, 0, 0, false, null)).ToList());
        var schema = new HolooSchemaResolver([Fake("customer","C_CODE","c_name"),
            Fake("other_lines","VoucherCode","Debit","Credit","Sarfasl_Code","Date_Line")]);
        Check(schema.Lines.Sql == "[custom]]].[other_lines]" && schema.Header(schema.Lines) == null &&
            schema.Customers.Select("c_code", "Absent") == "[C_CODE], NULL", "Alternate or missing fields failed");

        string[] fields = ["Sanad_Code", "Bed", "Bes", "Col_Code", "Moien_Code", "Tafzili_Code"];
        var candidate = Fake("SANAD_ITEM", [.. fields, "Comment_Line"]) with { Rows = 2 };
        var distractors = new[] { "ARZ_LIST", "CUS_AVAL", "CHK_AVAL", "TMP_SANAD", "SANAD_AVAL", "SANAD_BKUP" }
            .Select(name => Fake(name, [.. fields, "C_Code", "Comment_Line", "Joze"]) with { Rows = 5 });
        var apex = new HolooSchemaResolver([.. distractors, Fake("SANAD", [.. fields, "Comment_Line", "Joze"]),
            Fake("Unknown", fields) with { Rows = 5 }, candidate]);
        Check(apex.Lines.Name == "SANADITEM" && apex.Lines.Find(HolooSchemaResolver.Composite)!.Contains("[Moien_Code]"),
            "Populated Apex voucher lines should outrank auxiliary and empty tables");

        var store = new BackupStateStore(root);
        Check(store.Read() == new BackupState(null, true), "Unexpected startup defaults");
        store.Save(new BackupState(Path.Combine(root, "AutoHoloo1"), false));
        Check(new BackupStateStore(root).Read() == new BackupState(Path.Combine(root, "AutoHoloo1"), false),
            "Backup preference did not survive restart");
        File.Delete(Path.Combine(root, "state.json"));

        var party = new Party("01", "طرف", "", "", "", "", "", false);
        static Posting Line(string id, string date, decimal bed, decimal bes) =>
            new(id, "01", date, bed, bes, "شرح", "", "", "", false, "", "", "", "", "", "", "", "");
        List<Posting> lines = [Line("10","1402/02/02",100,0),Line("1","1402/01/01",200,0),
            Line("2","1402/02/01",0,300),Line("3","1402/02/01",700,0) with { Draft=true }];
        LedgerReport Calc(LedgerFilter filter) => LedgerService.Calculate(filter, [party], lines, [], [], [], "شرکت", "طرف", "");
        var f = new LedgerFilter(CustomerCode: "01", Mode: "dates", From: "۱۴۰۲/۰۲/۰۱", To: "1402/02/02", ExcludeDrafts: true);
        var report = Calc(f);
        Check(report.Opening.Balance == 200 && report.Rows.Count == 2 && report.Rows[0].Status == "بس" &&
            report.Rows[0].Balance == -100 && report.Totals.Status == "---" && report.Totals.Credit == 300, "Carry/credit/zero mismatch");
        Check(Calc(f with { OmitCarry = true }).Totals.Balance == -200, "Unexpected opening balance");
        Check(Calc(f with { Mode = "documents", From = "2", To = "10", Sort = "voucher" }).Rows.Last().Number == "10", "Numeric sort failed");
        Check(Calc(f with { Mode = "day" }).Rows.Single().Number == "2", "Day filter failed");

        var invoice = new Bill("2", "01", "007", "F", "9", false, "یادداشت", "AB12", 23935000);
        var item = new Item("007", "F", "01", "کالا", "2", "200", "", "1");
        var linked = LedgerService.Calculate(f with
        {
            BrokerCode = "9",
            HeaderComments = true,
            InvoiceComments = true,
            Expand = true,
            TaxId = true,
            FixedNumbers = true,
            NetAmount = true
        }, [party],
            [lines[2] with { Fixed = "123", Description = "سربرگ" }], [invoice], [item, item with { Order = "2" }], [], "", "", "");
        var line = linked.Rows.Single();
        Check(line.Number == "123" && line.Balance == -300 && line.Description.Contains("23,935,000") &&
            line.Description.Contains("AB12") && line.Description.Contains("یادداشت") && line.Description.Contains("سربرگ") &&
            line.Description.Split("کالا").Length == 3, "Linked invoice changed the amount or omitted details");
        Check(NumberToPersianWords.Rial(12.05m) == "دوازده ممیز صفر پنج ریال", "Fractional rial mismatch");

        var path = Path.Combine(root, "unit.xlsx");
        LedgerExcel.Save(path, report, f);
        using (var book = new XLWorkbook(path))
        {
            var sheet = book.Worksheet(1);
            Check(sheet.RightToLeft && sheet.Cell("G5").GetDouble() == 100 && sheet.Cell("H5").GetString() == "بس"
                && sheet.Cell("F7").GetDouble() == 300 && sheet.Cell("G7").GetDouble() == 0
                && sheet.Cell("E5").Style.NumberFormat.Format == "#,##0", "Incorrect Excel values or format");
        }
        File.Delete(path);
    }
}
