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
static void Require(bool condition)
{
    if (!condition) throw new Exception("Smoke assertion failed");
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
    Require((await client.GetAsync("/")).IsSuccessStatusCode);
    Require((await client.PostAsync("/api/drop", null)).StatusCode == HttpStatusCode.Unauthorized);
    client.DefaultRequestHeaders.Add(LocalApi.Header, "test");
    (await client.PostAsJsonAsync("/api/connect", settings)).EnsureSuccessStatusCode();
    foreach (var endpoint in new[] { "system/pick-backup-file", "drop" })
    {
        (await client.PostAsync("/api/" + endpoint, null)).EnsureSuccessStatusCode();
        var table = service.Inspector!.Tables.Single();
        Require(table.Rows == 60);
        var preview = await client.GetFromJsonAsync<JsonElement>("/api/preview/" + table.Id);
        Require(preview.GetProperty("rows").GetArrayLength() == 50);
        Require(preview.GetProperty("rows")[0][0].GetString() == "کی-private");
        (await client.PostAsync("/api/export", null)).EnsureSuccessStatusCode();
        Require(report.Contains("nvarchar") && !report.Contains("private"));
        var name = Path.GetFileNameWithoutExtension(Directory.GetFiles(root,"*.owner").Single());
        using var check = new SqlCommand("SELECT DATABASEPROPERTYEX(@db,'Updateability')",sql);
        check.Parameters.AddWithValue("@db",name);
        Require((string?)await check.ExecuteScalarAsync() == "READ_ONLY");
    }
    await app.StopAsync();
    await new BackupRestoreService(root, _ => { }).Sweep();
    Require(!Directory.EnumerateFiles(root,"*.owner").Any());
    Require(!Directory.EnumerateFiles(root,"*.bak").Any());
}
finally
{
    await service.Close();
    await Execute($"DROP DATABASE [{fixture.Name}]");
    File.Delete(path);
    Directory.Delete(root);
}
