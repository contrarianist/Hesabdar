using Microsoft.Data.SqlClient;
using System.Globalization;

namespace Hesabdar;

static class HolooRead
{
    internal static string Text(object value) => (Convert.ToString(value, CultureInfo.InvariantCulture) ?? "").Trim();
    internal static string Cell(SqlDataReader reader, int i) => Text(reader[i]);
    internal static bool Flag(string value) => value.ToUpperInvariant() is "TRUE" or "1" or "-1" or "Y" or "YES" or "بله";
    internal static string Jalali(object value) => value is DateTime date ? LedgerService.Jalali(date) : Text(value);
    internal static decimal Money(object value) => value == DBNull.Value ? 0 : Convert.ToDecimal(value, CultureInfo.InvariantCulture);

    // Batch foreign keys so voucher, invoice and item lookups never multiply accounting rows.
    internal static async Task<List<T>> Read<T>(SqlConnection connection, HolooTable table, string[] fields,
        Func<SqlDataReader, T> map, string? key = null, IEnumerable<string>? values = null, bool distinct = false)
    {
        var result = new List<T>();
        IEnumerable<string[]> batches = values == null ? [Array.Empty<string>()] :
            values.Where(v => v.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Chunk(500);
        foreach (var batch in batches)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"SELECT {(distinct ? "DISTINCT " : "")}{table.Select(fields)} FROM {table.Sql}";
            if (key != null)
            {
                var parameters = batch.Select((v, i) => cmd.Parameters.AddWithValue("@p" + i, v).ParameterName).ToArray();
                var column = table.Find(key) ?? throw new LedgerException("ستون ارتباطی پیدا نشد.");
                cmd.CommandText += $" WHERE LTRIM(RTRIM(CONVERT(nvarchar(4000),{column}))) IN ({string.Join(",", parameters)})";
            }
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync()) result.Add(map(reader));
        }
        return result;
    }

}
