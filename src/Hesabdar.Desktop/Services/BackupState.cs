using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hesabdar;

record AutoLoadPreference([property: JsonRequired] bool AutoLoadLast);
record BackupState(string? LastBackupPath = null, bool AutoLoadLast = true)
{
    public object View() => new { LastBackupPath, LastBackupExists = File.Exists(LastBackupPath), AutoLoadLast };
}

sealed class BackupStateStore(string root)
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    readonly string file = Path.Combine(root, "state.json");

    public BackupState Read()
    {
        try { return JsonSerializer.Deserialize<BackupState>(File.ReadAllText(file), Json) ?? new(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    public void Save(BackupState state)
    {
        var temp = file + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(state, Json));
            File.Move(temp, file, overwrite: true);
        }
        finally { File.Delete(temp); }
    }
}
