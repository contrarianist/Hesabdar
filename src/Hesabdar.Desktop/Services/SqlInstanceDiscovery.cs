using Microsoft.Data.SqlClient;
using System.Text.RegularExpressions;

namespace Hesabdar;

record Settings(string Server, string? User = null, string? Password = null)
{
    public async Task<SqlConnection> Open(string database = "master")
    {
        if (!Regex.IsMatch(Server, @"\A(?:(?:\.|\(local\)|localhost|127\.0\.0\.1)(?:\\[\w$-]+)?|\(localdb\)\\[\w$-]+)\z", RegexOptions.IgnoreCase))
            throw new ArgumentException("Local instance required");
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = Server, InitialCatalog = database, IntegratedSecurity = User is null,
            TrustServerCertificate = true, Pooling = false, ConnectTimeout = 5,
            ConnectRetryCount = 0, ApplicationName = "Hesabdar"
        };
        if (User != null)
        {
            builder.UserID = User;
            builder.Password = Password ?? "";
        }
        var connection = new SqlConnection(builder.ConnectionString);
        try
        {
            await connection.OpenAsync();
            using var check = new SqlCommand("SELECT SERVERPROPERTY('MachineName')", connection);
            if (!string.Equals(await check.ExecuteScalarAsync() as string, Environment.MachineName, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException();
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }
}

static class SqlInstanceDiscovery
{
    static readonly string[] Candidates = [@".\SQLEXPRESS", @".\HOLOO", "(local)", @"localhost\SQLEXPRESS", @"(localdb)\MSSQLLocalDB"];

    public static async Task<Settings> Connect(Settings input)
    {
        foreach (var server in input.Server == "" ? Candidates : new[] { input.Server })
        {
            var settings = input with { Server = server };
            try
            {
                using var connection = await settings.Open();
                return settings;
            }
            catch (Exception) when (input.Server == "") { }
        }
        throw new InvalidOperationException();
    }
}
