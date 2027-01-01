using Hesabdar;
using Microsoft.Data.SqlClient;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

var root = Directory.CreateTempSubdirectory("Hesabdar").FullName;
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

await Execute($"CREATE DATABASE [{fixture.Name}]");
try
{
    await Execute($"""
        CREATE TABLE [{fixture.Name}].dbo.[A]]B] (label nvarchar(32));
        INSERT INTO [{fixture.Name}].dbo.[A]]B] SELECT TOP (60) N'كي-private' FROM sys.all_objects;
        BACKUP DATABASE [{fixture.Name}] TO DISK=@path WITH COPY_ONLY;
        """);
    string report = "";
    await using var app = LocalApi.Create("test", service, () => path, () => path, json => { report = json; return true; });
    await app.StartAsync();
    using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
    await EnsureOk(await client.GetAsync("/"));
    using var unauthorized = await client.PostAsync("/api/drop", null);
    Require(unauthorized.StatusCode == HttpStatusCode.Unauthorized,
        $"Expected HTTP 401 for /api/drop without a token, received {(int)unauthorized.StatusCode}.");
    client.DefaultRequestHeaders.Add(LocalApi.Header, "test");
    await EnsureOk(await client.PostAsJsonAsync("/api/connect", settings));
    foreach (var endpoint in new[] { "system/pick-backup-file", "drop" })
    {
        await EnsureOk(await client.PostAsync("/api/" + endpoint, null));
        var table = service.Inspector!.Tables.Single();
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
        var name = Path.GetFileNameWithoutExtension(Directory.GetFiles(root,"*.owner").Single());
        // Catalog metadata remains available after LocalDB auto-closes the restored database.
        using var check = new SqlCommand("SELECT is_read_only FROM sys.databases WHERE name = @db", sql);
        check.Parameters.AddWithValue("@db", name);
        Require((bool?)await check.ExecuteScalarAsync() == true,
            $"{endpoint}: sys.databases did not confirm read-only access for {name}.");
    }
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
    Directory.Delete(root);
}
