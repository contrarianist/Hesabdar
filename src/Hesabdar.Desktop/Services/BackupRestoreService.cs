using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Data.SqlClient;

namespace Hesabdar;

class BackupRestoreService(string root, Action<string> progress)
{
    public BackupStateStore State { get; } = new(root);
    Settings? selected;
    (TempDb Db, Settings Login)? active;
    public SchemaInspector? Inspector { get; private set; }

    string Marker(TempDb db) => Path.Combine(root, db.Name + ".owner");
    static readonly string Staging = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Hesabdar", "Staging");

    string Stage(TempDb db, bool shared) => Path.Combine(shared ? Staging : root, db.Name + ".bak");

    static bool IsStageFailure(Exception ex) => ex is UnauthorizedAccessException
        or System.Security.SecurityException or IOException or System.ComponentModel.Win32Exception
        or ArgumentException or PlatformNotSupportedException;

    FileStream CreateStage(TempDb db)
    {
        try
        {
            Directory.CreateDirectory(Staging);
            var stream = File.Open(Stage(db, true), FileMode.CreateNew, FileAccess.Write, FileShare.None);
            // Never copy financial data into a file with inherited ProgramData permissions.
            if (TryLockDownStageFile(stream.Name)) return stream;
            stream.Dispose();
            File.Delete(stream.Name);
        }
        catch (Exception ex) when (IsStageFailure(ex))
        {
            // ProgramData may be unavailable to a standard Windows user.
        }
        return File.Open(Stage(db, false), FileMode.CreateNew, FileAccess.Write, FileShare.None);
    }

    static bool TryLockDownStageFile(string path)
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var acl = new FileSecurity();
            acl.SetAccessRuleProtection(true, false);
            acl.AddAccessRule(new FileSystemAccessRule(identity.User!, FileSystemRights.FullControl, AccessControlType.Allow));
            acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
                FileSystemRights.Read, AccessControlType.Allow));
            new FileInfo(path).SetAccessControl(acl);
            return true;
        }
        catch (Exception ex) when (IsStageFailure(ex))
        {
            return false;
        }
    }

    static void DeleteStage(string path)
    {
        // File.Delete tolerates a missing file, but the staging directory may also be gone.
        try { File.Delete(path); }
        catch (DirectoryNotFoundException) { }
    }

    // A single-line marker from an earlier version always refers to the profile directory.
    async Task<(string Server, string Path)> ReadMarker(TempDb db)
    {
        var lines = await File.ReadAllLinesAsync(Marker(db));
        return (lines[0], Stage(db, lines.ElementAtOrDefault(1) == "ProgramData"));
    }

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
                var (server, path) = await ReadMarker(db);
                if (retry != null && !server.Equals(retry.Server, StringComparison.OrdinalIgnoreCase)) continue;
                DeleteStage(path);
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
        // A previous orphan sweep may already have removed both files.
        if (!File.Exists(Marker(db))) return;
        DeleteStage((await ReadMarker(db)).Path);
        File.Delete(Marker(db));
    }

    public async Task Close()
    {
        if (active is not { } current) return;
        await Cleanup(current.Db, current.Login);
        active = null;
        Inspector = null;
    }

    static bool TryGrantRead(string file, string account)
    {
        try
        {
            var info = new FileInfo(file);
            var acl = info.GetAccessControl();
            acl.AddAccessRule(new FileSystemAccessRule(new NTAccount(account),
                FileSystemRights.Read, AccessControlType.Allow));
            info.SetAccessControl(acl);
            return true;
        }
        catch (Exception ex) when (ex is IdentityNotMappedException or UnauthorizedAccessException
            or System.Security.SecurityException or IOException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            // The engine may already have access. RESTORE HEADERONLY is the definitive check.
            return false;
        }
    }

    static async Task GrantRead(SqlConnection connection, string file)
    {
        try
        {
            using var lookup = new SqlCommand("""
                SELECT service_account FROM sys.dm_server_services
                WHERE process_id = CONVERT(int, SERVERPROPERTY('ProcessID'))
                """, connection);
            if (await lookup.ExecuteScalarAsync() is string account && TryGrantRead(file, account)) return;
        }
        catch (SqlException) { /* Older builds and logins without VIEW SERVER STATE. */ }

        try
        {
            using var cmd = new SqlCommand("""
                SELECT CASE WHEN SERVERPROPERTY('IsLocalDB')=1 THEN NULL
                    WHEN SERVERPROPERTY('InstanceName') IS NULL THEN N'MSSQLSERVER'
                    ELSE N'MSSQL$'+CONVERT(nvarchar(128),SERVERPROPERTY('InstanceName')) END
                """, connection);
            if (await cmd.ExecuteScalarAsync() is string service)
                TryGrantRead(file, @"NT SERVICE\" + service);
        }
        catch (SqlException) { /* The file may already be readable. */ }
    }

    public async Task<object> Load(string source)
    {
        var login = selected ?? throw new InvalidOperationException();
        var db = new TempDb(Guid.NewGuid());
        string? path = null;
        progress("inspect");
        using var connection = await login.Open();
        var repository = new RestoreRepository(connection);
        try
        {
            await using (var input = File.OpenRead(source))
            await using (var output = CreateStage(db))
            {
                path = output.Name;
                var marker = path == Stage(db, true) ? login.Server + "\nProgramData" : login.Server;
                await File.WriteAllTextAsync(Marker(db), marker);
                await input.CopyToAsync(output);
            }
            await GrantRead(connection, path);
            var header = await repository.Inspect(path);
            progress("restore");
            await repository.Restore(db, path, header.Position);
            var inspector = new SchemaInspector(login, db);
            var profile = await inspector.ReadSchema();
            await Close();
            active = (db, login);
            Inspector = inspector;
            bool remembered = true;
            try { State.Save(State.Read() with { LastBackupPath = Path.GetFullPath(source) }); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Preference storage must not invalidate a successful restore.
                remembered = false;
            }
            return new { file = Path.GetFileName(source), header, profile, inspector.Tables, login.Server, remembered };
        }
        catch
        {
            try { if (File.Exists(Marker(db))) await Cleanup(db, login); }
            catch { progress("cleanup"); }
            throw;
        }
        finally
        {
            try { if (path != null) DeleteStage(path); }
            catch { progress("cleanup"); }
        }
    }
}
