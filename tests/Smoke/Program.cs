using Hesabdar;
using Microsoft.Data.SqlClient;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

var root = Directory.CreateTempSubdirectory("Hesabdar").FullName;
LedgerChecks.Run(root);
InvoiceChecks.Run(root);
var excel = Path.Combine(root, "ledger.xlsx");
var path = Path.Combine(root, "AutoHoloo1");
var settings = new Settings(@"(localdb)\MSSQLLocalDB");
var fixture = new TempDb(Guid.NewGuid());
var service = new BackupRestoreService(root, _ => { });
using var sql = await settings.Open();
async Task Execute(string text)
{
    using var command = new SqlCommand(text, sql);
    command.Parameters.AddWithValue("@path", path);
    await command.ExecuteNonQueryAsync();
}
static async Task EnsureOk(HttpResponseMessage res)
{
    if (res.IsSuccessStatusCode) return;
    var body = await res.Content.ReadAsStringAsync();
    Console.Error.WriteLine($"{res.RequestMessage?.RequestUri?.AbsolutePath} HTTP {(int)res.StatusCode} {res.StatusCode}: {body}");
    res.EnsureSuccessStatusCode();
}

static void Require(bool condition, string message = "Smoke assertion failed")
{
    if (condition) return;
    Console.Error.WriteLine(message);
    throw new InvalidOperationException(message);
}

async Task VerifyReadOnly(string endpoint, string name)
{
    const string prefix = "Hesabdar_Temp_";
    Require(name.StartsWith(prefix, StringComparison.Ordinal) &&
        Guid.TryParseExact(name[prefix.Length..], "N", out _) && name != fixture.Name,
        $"{endpoint}: refusing to probe unexpected database {name}.");

    using var master = await settings.Open();
    using var check = new SqlCommand("""
        SELECT is_read_only, state_desc, is_auto_close_on,
               CONVERT(nvarchar(64), DATABASEPROPERTYEX(name, 'Updateability')) AS Updateability
        FROM sys.databases WHERE name = @db
        """, master);
    check.Parameters.AddWithValue("@db", name);
    using var reader = await check.ExecuteReaderAsync();
    var found = await reader.ReadAsync();
    var metadata = found ? string.Join(", ", Enumerable.Range(0, reader.FieldCount)
        .Select(i => $"{reader.GetName(i)}={(reader.IsDBNull(i) ? "<NULL>" : reader.GetValue(i))}")) : "<no row>";
    var context = $"{endpoint}: {name} sys.databases: {metadata}";
    Require(found && reader[0] is true && reader[2] is false,
        $"{context}. Expected READ_ONLY ON and AUTO_CLOSE OFF.");

    using var restored = await settings.Open(name);
    using var probe = new SqlCommand("CREATE TABLE dbo.__ro_probe (id int)", restored);
    try
    {
        await probe.ExecuteNonQueryAsync();
    }
    catch (SqlException ex)
    {
        Require(ex.Number == 3906, $"{context}. Expected SQL 3906, received {ex.Number}: {ex.Message}");
        return;
    }
    Require(false, $"{context}. CREATE TABLE unexpectedly succeeded.");
}

await Execute($"CREATE DATABASE [{fixture.Name}]");
try
{
    await Execute($"""
        CREATE TABLE [{fixture.Name}].dbo.[A]]B] (label nvarchar(32));
        INSERT INTO [{fixture.Name}].dbo.[A]]B] SELECT TOP (60) N'كي-private' FROM sys.all_objects;
        CREATE TABLE [{fixture.Name}].dbo.Customer(C_CODE varchar(8), C_Name nvarchar(60), C_GroupCode int);
        INSERT INTO [{fixture.Name}].dbo.Customer VALUES ('00011',N'كيان',5),('00012',N'دوم',5);
        CREATE TABLE [{fixture.Name}].dbo.C_GROUP(G_Code int,G_Name nvarchar(20));
        INSERT INTO [{fixture.Name}].dbo.C_GROUP VALUES(5,N'فروش');
        CREATE TABLE [{fixture.Name}].dbo.MSETUP2(Company_Name nvarchar(20));
        INSERT INTO [{fixture.Name}].dbo.MSETUP2 VALUES(N'آزمایش');
        CREATE TABLE [{fixture.Name}].dbo.S_HEADER(Sanad_Code int, Sanad_Date char(10), Sanad_Comment nvarchar(20));
        INSERT INTO [{fixture.Name}].dbo.S_HEADER VALUES(1,'1402/01/01',N'اول'),(2,'1402/02/01',N'دوم'),(3,'1402/02/02',N'سوم');
        CREATE TABLE [{fixture.Name}].dbo.S_DATA(Sanad_Code int, C_Code varchar(8), Bed money, Bes money, Comment_Line nvarchar(20));
        INSERT INTO [{fixture.Name}].dbo.S_DATA VALUES(1,'00011',1000,0,N'افتتاح'),(2,'00011',0,400,N'شرح'),
            (3,'00011',900,0,N'ابطال'),(1,'00012',10,0,N'دیگر');
        CREATE TABLE [{fixture.Name}].dbo.FACTURE(Sanad_Code int,C_Code varchar(8),Fac_Code int,Fac_Type char(1),
            VasetehCode int, [Delete] bit, Sum_Price money, Takhfif money, Fac_Date char(10), Naghd_Moddat int);
        INSERT INTO [{fixture.Name}].dbo.FACTURE VALUES(2,'00011',1,'F',7,0,450,50,'1402/02/01',0),(3,'00011',1,'K',7,1,900,0,'1402/02/02',1);
        CREATE TABLE [{fixture.Name}].dbo.FACTART(Fac_Code int,Fac_Type char(1),A_Code int,Few_Article int, Price_BS money, SumTakhfifSatri_P money, Scot money, Levy money, VahedCode int);
        INSERT INTO [{fixture.Name}].dbo.FACTART VALUES(1,'F',10,2,150,50,20,5,1),(1,'F',11,3,50,0,12,3,1),(1,'K',12,4,225,0,0,0,1);
        CREATE TABLE [{fixture.Name}].dbo.VAHED(VahedCode int,VahedName nvarchar(10));
        INSERT INTO [{fixture.Name}].dbo.VAHED VALUES(1,N'عدد');
        CREATE TABLE [{fixture.Name}].dbo.ARTICLE(A_Code int,A_Name nvarchar(20));
        INSERT INTO [{fixture.Name}].dbo.ARTICLE VALUES(10,N'مداد'),(11,N'دفتر'),(12,N'خط‌کش');
        BACKUP DATABASE [{fixture.Name}] TO DISK=@path WITH COPY_ONLY;
        """);
    string report = "";
    await using var app = LocalApi.Create("test", service, () => path, () => path, json => { report = json; return true; }, _ => excel);
    await app.StartAsync();
    using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
    await EnsureOk(await client.GetAsync("/"));
    using var unauthorized = await client.PostAsync("/api/drop", null);
    Require(unauthorized.StatusCode == HttpStatusCode.Unauthorized,
        $"Expected HTTP 401 for /api/drop without a token, received {(int)unauthorized.StatusCode}.");
    client.DefaultRequestHeaders.Add(LocalApi.Header, "test");
    await EnsureOk(await client.PostAsJsonAsync("/api/connect", settings));
    var initial = await client.GetFromJsonAsync<JsonElement>("/api/state");
    Require(initial.GetProperty("autoLoadLast").GetBoolean() && !initial.GetProperty("lastBackupExists").GetBoolean(),
        "First launch should enable auto-load without a file");
    await EnsureOk(await client.PostAsJsonAsync("/api/state", new { autoLoadLast = false }));
    foreach (var endpoint in new[] { "system/pick-backup-file", "drop" })
    {
        await EnsureOk(await client.PostAsync("/api/" + endpoint, null));
        var saved = await client.GetFromJsonAsync<JsonElement>("/api/state");
        Require(saved.GetProperty("lastBackupExists").GetBoolean() && saved.GetProperty("lastBackupPath").GetString() == path &&
            !saved.GetProperty("autoLoadLast").GetBoolean(), $"{endpoint}: file or opt-out not retained");
        var table = service.Inspector!.Tables.Single(t => t.Name == "A]B");
        Require(table.Rows == 60, $"{endpoint}: expected 60 restored rows, found {table.Rows}.");
        using var response = await client.GetAsync("/api/preview/" + table.Id);
        await EnsureOk(response);
        var preview = await response.Content.ReadFromJsonAsync<JsonElement>();
        var rows = preview.GetProperty("rows");
        Require(rows.GetArrayLength() == 50, $"{endpoint}: expected 50 preview rows, found {rows.GetArrayLength()}.");
        Require(rows[0][0].GetString() == "کی-private", $"{endpoint}: Persian character normalization failed.");
        await EnsureOk(await client.PostAsync("/api/export", null));
        Require(report.Contains("nvarchar"), $"{endpoint}: schema export omitted the nvarchar type.");
        Require(!report.Contains("private"), $"{endpoint}: schema export included private row data.");
        var name = Path.GetFileNameWithoutExtension(Directory.GetFiles(root, "*.owner").Single());
        await VerifyReadOnly(endpoint, name);
    }
    async Task<JsonElement> Ledger(string route, object? filter = null)
    {
        var url = "/api/ledger/" + route;
        using var response = filter == null ? await client.GetAsync(url) : await client.PostAsJsonAsync(url, filter);
        await EnsureOk(response);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
    var customer = (await Ledger("customers?q=" + Uri.EscapeDataString("کیان")))[0];
    Require(customer.GetProperty("code").GetString() == "00011", "Normalized party lookup failed");
    Require((await Ledger("groups"))[0].GetProperty("name").GetString() == "فروش", "Group lookup failed");
    Require((await Ledger("brokers"))[0].GetProperty("code").GetString() == "7", "Invoice broker lookup failed");
    var filter = new LedgerFilter(CustomerCode: "00011", Mode: "day", From: "1402/02/01", Expand: true, TaxId: true, NetAmount: true);
    var statement = await Ledger("report", filter);
    var movement = statement.GetProperty("rows").EnumerateArray().Single();
    var description = movement.GetProperty("description").GetString()!;
    Require(description.Contains("مداد") && description.Contains("دفتر") && !description.Contains("خط‌کش")
        && description.Contains("400"), "Invoice types or item expansion failed");
    Require(statement.GetProperty("company").GetString() == "آزمایش" && movement.GetProperty("balance").GetDecimal() == 600,
        "Expected header mapping and opening balance without item multiplication");
    var group = await Ledger("report", new LedgerFilter(GroupCode: "5"));
    Require(group.GetProperty("totals").GetProperty("balance").GetDecimal() == 610, "Group total or void exclusion failed");
    var cancelled = await Ledger("report", new LedgerFilter(CustomerCode: "00011", BrokerCode: "7", OnlyVoided: true));
    Require(cancelled.GetProperty("totals").GetProperty("balance").GetDecimal() == 900, "Broker or void-only filter failed");
    Require((await Ledger("export/excel", filter)).GetProperty("saved").GetBoolean(), "Excel export failed");
    using (var workbook = new ClosedXML.Excel.XLWorkbook(excel))
    {
        var sheet = workbook.Worksheet(1);
        var posting = sheet.RowsUsed().Single(row => row.Cell(3).GetString() == "1402/02/01");
        Require(sheet.RightToLeft && posting.Cell(7).GetDouble() == 600, "Invalid Excel report");
    }
    File.Delete(excel);
    async Task<JsonElement> InvoiceRequest(string route, object? body = null)
    {
        var url = "/api/invoices" + route;
        using var response = body == null ? await client.GetAsync(url) : await client.PostAsJsonAsync(url, body);
        await EnsureOk(response);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
    var types = await InvoiceRequest("/types");
    Require(types.GetArrayLength() == 2 && types[0].GetProperty("name").GetString() == "فروش", "Invoice types mismatch");
    var query = new InvoiceFilter("F", "1", "1", "کیان", "1402/02/01", "1402/02/01", "مداد", "cash");
    Require((await InvoiceRequest("", query)).GetArrayLength() == 1, "Filtered invoice search failed");
    Require((await InvoiceRequest("", new InvoiceFilter())).GetArrayLength() == 1, "Voided invoice leaked");
    Require((await InvoiceRequest("/batch", new InvoiceFilter(IncludeVoided: true))).GetArrayLength() == 2, "Batch missing purchase");
    var detail = await InvoiceRequest("/F/1");
    var amounts = detail.GetProperty("header").GetProperty("totals");
    Require(amounts.GetProperty("gross").GetDecimal() == 450 && amounts.GetProperty("discount").GetDecimal() == 50 &&
        amounts.GetProperty("net").GetDecimal() == 400 && amounts.GetProperty("vat").GetDecimal() == 32 &&
        amounts.GetProperty("levy").GetDecimal() == 8 && amounts.GetProperty("total").GetDecimal() == 440, "Invoice total mismatch");
    Require(detail.GetProperty("words").GetString() == "چهارصد و چهل ریال" &&
        detail.GetProperty("lines")[0].GetProperty("unit").GetString() == "عدد", "Invoice words or units missing");
    await InvoiceRequest("/export/excel", query);
    using (var book = new ClosedXML.Excel.XLWorkbook(excel))
        Require(book.Worksheet(1).Cell("M2").GetDouble() == 440 && book.Worksheet(2).RowsUsed().Count() == 3,
            "Item search must export the whole invoice");
    await EnsureOk(await client.PostAsJsonAsync("/api/state", new { autoLoadLast = true }));
    Require(new BackupStateStore(root).Read() == new BackupState(path, true), "Toggle lost the saved file");
    await Execute($"""
        DROP TABLE [{fixture.Name}].dbo.S_DATA, [{fixture.Name}].dbo.Customer, [{fixture.Name}].dbo.C_GROUP;
        """);
    await Execute($"""
        DELETE FROM [{fixture.Name}].dbo.MSETUP2;
        CREATE TABLE [{fixture.Name}].dbo.CompName(CompName nvarchar(40));
        INSERT INTO [{fixture.Name}].dbo.CompName VALUES (N'شرکت نمونه');
        CREATE TABLE [{fixture.Name}].dbo.CustomerGroup(GroupID int, GroupName nvarchar(30));
        INSERT INTO [{fixture.Name}].dbo.CustomerGroup VALUES(8,N'نمونه');
        CREATE TABLE [{fixture.Name}].dbo.Customer(C_Code varchar(8), C_Name nvarchar(30), GroupId int,
            Col_Code_Bed char(3), Moien_Code_Bed char(3), Tafzili_Code_Bed char(3),
            Col_Code_Bes char(3), Moien_Code_Bes char(3), Tafzili_Code_Bes char(3));
        INSERT INTO [{fixture.Name}].dbo.Customer VALUES
            ('01',N'اول',8,'10','02','01','20','02','01'), ('02',N'دوم',8,'10','02','02','20','02','02');
        CREATE TABLE [{fixture.Name}].dbo.CustomerSarfasl(CustCode varchar(8), SarBed char(8), SarBes char(8));
        INSERT INTO [{fixture.Name}].dbo.CustomerSarfasl VALUES('01','110201','210201'),('01','100201','200201');
        CREATE TABLE [{fixture.Name}].dbo.ARZ_LIST(Sanad_Code int,Bed money,Bes money,C_Code varchar(8),Joze int);
        INSERT INTO [{fixture.Name}].dbo.ARZ_LIST VALUES(1,999,0,'01',1);
        CREATE TABLE [{fixture.Name}].dbo.SANAD_ITEM(Sanad_Code int,Bed money,Bes money,Sarfasl_Code char(8),
            Col_Code char(3),Moien_Code char(3),Tafzili_Code char(3),Show_Daftar bit);
        INSERT INTO [{fixture.Name}].dbo.SANAD_ITEM VALUES
            (1,100,0,'110201','11','02','01',1),(2,0,30,'210201','21','02','01',1),
            (1,10,0,'100201','10','02','01',1),(2,0,5,'200201','20','02','01',1),
            (1,20,0,'100202','10','02','02',1),(2,0,2,'200202','20','02','02',1);
        """);
    foreach (var format in new[] { "Sarfasl_Code", "composite" })
    {
        if (format == "composite")
            await Execute($"ALTER TABLE [{fixture.Name}].dbo.SANAD_ITEM DROP COLUMN Sarfasl_Code");
        await Execute($"BACKUP DATABASE [{fixture.Name}] TO DISK=@path WITH INIT, COPY_ONLY");
        await EnsureOk(await client.PostAsync("/api/load-last", null));
        var single = await Ledger("report", new LedgerFilter(CustomerCode: "01"));
        Require(single.GetProperty("rows").GetArrayLength() == 4 &&
            single.GetProperty("totals").GetProperty("balance").GetDecimal() == 75 &&
            single.GetProperty("company").GetString() == "شرکت نمونه", $"{format}: Apex mapping or company fallback failed");
        var combined = await Ledger("report", new LedgerFilter(GroupCode: "8"));
        Require(combined.GetProperty("rows").GetArrayLength() == 6 &&
            combined.GetProperty("totals").GetProperty("balance").GetDecimal() == 93, $"{format}: group mapping failed");
    }
    File.Delete(path);
    Require(!(await client.GetFromJsonAsync<JsonElement>("/api/state")).GetProperty("lastBackupExists").GetBoolean() &&
        (await client.PostAsync("/api/load-last", null)).StatusCode == HttpStatusCode.BadRequest,
        "Missing backup should be detected before restore");
    await app.StopAsync();
    // Simulate crashes after deleting the staged file in either location.
    foreach (var suffix in new[] { "", "\nProgramData" })
    {
        var orphan = new TempDb(Guid.NewGuid());
        await File.WriteAllTextAsync(Path.Combine(root, orphan.Name + ".owner"), settings.Server + suffix);
    }
    await new BackupRestoreService(root, _ => { }).Sweep();
    Require(!Directory.EnumerateFiles(root, "*.owner").Any(), "Orphan sweep left ownership markers in the profile directory.");
    Require(!Directory.EnumerateFiles(root, "*.bak").Any(), "Orphan sweep left staged backups in the profile directory.");
}
finally
{
    await service.Close();
    await Execute($"DROP DATABASE [{fixture.Name}]");
    File.Delete(path);
    File.Delete(excel);
    File.Delete(Path.Combine(root, "state.json"));
    Directory.Delete(root);
}
