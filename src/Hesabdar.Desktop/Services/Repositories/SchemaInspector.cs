using System.Globalization;
using Microsoft.Data.SqlClient;

namespace Hesabdar;

record Column(string Name, string Type, short MaxLength, byte Precision, byte Scale, bool Nullable, string? Collation);
record Table(int Id, string Schema, string Name, long Rows, List<Column> Columns);

class SchemaInspector(Settings login, TempDb db)
{
    public List<Table> Tables { get; } = [];
    public Task<SqlConnection> OpenReadOnly() => login.Open(db.Name);
    public string Company { get; private set; } = "";
    LedgerService? ledger;
    public LedgerService Ledger => ledger ??= new LedgerService(this);

    static string Quote(string name) => "[" + name.Replace("]", "]]") + "]";
    static string Display(object value) => (Convert.ToString(value, CultureInfo.InvariantCulture) ?? "")
        .Replace('ي', 'ی').Replace('ك', 'ک');

    public async Task<Dictionary<string,string>> ReadSchema()
    {
        using var connection = await login.Open(db.Name);
        using var cmd = new SqlCommand("""
            SELECT t.object_id,s.name,t.name,p.n,c.name,y.name,c.max_length,c.precision,c.scale,c.is_nullable,c.collation_name
            FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id
            JOIN sys.columns c ON c.object_id=t.object_id
            JOIN sys.types y ON y.user_type_id=c.user_type_id
            CROSS APPLY (SELECT COALESCE(SUM(rows),0) n FROM sys.partitions
                WHERE object_id=t.object_id AND index_id IN (0,1)) p
            WHERE t.is_ms_shipped=0 ORDER BY s.name,t.name,t.object_id,c.column_id
            """, connection);
        using (var r = await cmd.ExecuteReaderAsync())
        {
            while (await r.ReadAsync())
            {
                if (Tables.LastOrDefault()?.Id != r.GetInt32(0))
                    Tables.Add(new(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetInt64(3), []));
                Tables[^1].Columns.Add(new(r.GetString(4), r.GetString(5), r.GetInt16(6), r.GetByte(7),
                    r.GetByte(8), r.GetBoolean(9), r.IsDBNull(10) ? null : r.GetString(10)));
            }
        }
        var profile = new Dictionary<string,string>();
        var resolver = new HolooSchemaResolver(Tables);
        foreach (var table in resolver.Profiles)
        {
            foreach (var (key, aliases) in HolooSchemaResolver.ProfileFields)
            {
                if (profile.ContainsKey(key) || table.Find(aliases) is not string column) continue;
                cmd.CommandText = $"SELECT TOP (1) {column} FROM {table.Sql} WHERE {column} IS NOT NULL";
                var value = await cmd.ExecuteScalarAsync();
                if (value != null && !string.IsNullOrWhiteSpace(Display(value)))
                    profile[key] = Display(value).Trim();
            }
        }
        Company = profile.GetValueOrDefault("company", "");
        return profile;
    }

    public async Task<object> Preview(int id)
    {
        var table = Tables.Single(t => t.Id == id);
        using var connection = await login.Open(db.Name);
        using var cmd = new SqlCommand($"SELECT TOP (50) * FROM {Quote(table.Schema)}.{Quote(table.Name)}", connection);
        using var r = await cmd.ExecuteReaderAsync();
        var columns = Enumerable.Range(0,r.FieldCount).Select(i => Display(r.GetName(i))).ToArray();
        var rows = new List<string?[]>();
        while (await r.ReadAsync())
        {
            var row = new string?[r.FieldCount];
            for (int i = 0; i < row.Length; i++)
            {
                row[i] = r.GetValue(i) switch
                {
                    DBNull => null,
                    byte[] bytes => $"[{bytes.Length:N0} bytes]",
                    DateTime date => date.ToString("yyyy/MM/dd HH:mm:ss", CultureInfo.GetCultureInfo("fa-IR")),
                    _ => Display(r.GetValue(i))
                };
            }
            rows.Add(row);
        }
        return new { columns, rows };
    }
}
