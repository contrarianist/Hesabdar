using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Data.SqlClient;

namespace Hesabdar;

class BackupRestoreService(string root, Action<string> progress)
{
    Settings? selected;
    (TempDb Db, Settings Login)? active;
    public SchemaInspector? Inspector { get; private set; }

    string Marker(TempDb db) => Path.Combine(root, db.Name + ".owner");
    string Stage(TempDb db) => Path.Combine(root, db.Name + ".bak");

    // One exclusive application lock per Windows profile, held through shutdown.
    // Markers survive crashes but never contain credentials or source paths.
    public async Task Sweep(Settings? retry = null)
    {
        foreach (var marker in Directory.EnumerateFiles(root, "Hesabdar_Temp_*.owner"))
        {
            if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(marker)["Hesabdar_Temp_".Length..], "N", out var id)) continue;
            var db = new TempDb(id);
            if (active?.Db == db) continue;
            try
            {
                var server = await File.ReadAllTextAsync(marker);
                if (retry != null && !server.Equals(retry.Server, StringComparison.OrdinalIgnoreCase)) continue;
                File.Delete(Stage(db));
                await Cleanup(db, retry ?? new Settings(server));
            }
            catch { progress("cleanup"); }
        }
    }

    public async Task<string> Connect(Settings input)
    {
        selected = await SqlInstanceDiscovery.Connect(input);
        await Sweep(selected);
        return selected.Server;
    }

    async Task Cleanup(TempDb db, Settings login)
    {
        using var connection = await login.Open();
        await new RestoreRepository(connection).Drop(db);
        File.Delete(Stage(db));
        File.Delete(Marker(db));
    }

    public async Task Close()
    {
        if (active is not { } current) return;
        await Cleanup(current.Db, current.Login);
        active = null;
        Inspector = null;
    }

    static async Task GrantRead(SqlConnection connection, string file)
    {
        using var cmd = new SqlCommand("""
            SELECT CASE WHEN SERVERPROPERTY('IsLocalDB')=1 THEN NULL
                WHEN SERVERPROPERTY('InstanceName') IS NULL THEN N'MSSQLSERVER'
                ELSE N'MSSQL$'+CONVERT(nvarchar(128),SERVERPROPERTY('InstanceName')) END
            """, connection);
        if (await cmd.ExecuteScalarAsync() is not string service) return;
        var info = new FileInfo(file);
        var acl = info.GetAccessControl();
        acl.AddAccessRule(new FileSystemAccessRule(new NTAccount(@"NT SERVICE\" + service),
            FileSystemRights.Read, AccessControlType.Allow));
        info.SetAccessControl(acl);
    }

    public async Task<object> Load(string source)
    {
        var login = selected ?? throw new InvalidOperationException();
        var db = new TempDb(Guid.NewGuid());
        var path = Stage(db);
        progress("inspect");
        using var connection = await login.Open();
        var repository = new RestoreRepository(connection);
        await File.WriteAllTextAsync(Marker(db), login.Server);
        try
        {
            await using (var input = File.OpenRead(source))
            await using (var output = File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await input.CopyToAsync(output);
            await GrantRead(connection, path);
            var header = await repository.Inspect(path);
            progress("restore");
            await repository.Restore(db, path, header.Position);
            var inspector = new SchemaInspector(login, db);
            var profile = await inspector.ReadSchema();
            await Close();
            active = (db, login);
            Inspector = inspector;
            return new { file = Path.GetFileName(source), header, profile, inspector.Tables, login.Server };
        }
        catch
        {
            try { await Cleanup(db, login); }
            catch { progress("cleanup"); }
            throw;
        }
        finally
        {
            try { File.Delete(path); }
            catch { progress("cleanup"); }
        }
    }
}
