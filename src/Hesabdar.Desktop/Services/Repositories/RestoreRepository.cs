using Microsoft.Data.SqlClient;
using System.Data;

namespace Hesabdar;

record BackupHeader(string Database, DateTime Date, string Version, int Position);
record TempDb(Guid Id)
{
    public string Name => $"Hesabdar_Temp_{Id:N}";
}

class RestoreRepository(SqlConnection connection)
{
    SqlCommand Command(string sql, string path, int position = 1)
    {
        var cmd = new SqlCommand(sql, connection) { CommandTimeout = 3600 };
        cmd.Parameters.Add("@path", SqlDbType.NVarChar, 4000).Value = path;
        cmd.Parameters.Add("@position", SqlDbType.Int).Value = position;
        return cmd;
    }

    public async Task<BackupHeader> Inspect(string path)
    {
        using var cmd = Command("RESTORE HEADERONLY FROM DISK=@path", path);
        using var reader = await cmd.ExecuteReaderAsync();
        BackupHeader? latest = null;
        while (await reader.ReadAsync())
        {
            if (Convert.ToInt32(reader["BackupType"]) != 1 || reader["BackupFinishDate"] is not DateTime date) continue;
            if (latest == null || date >= latest.Date)
                latest = new((string)reader["DatabaseName"], date,
                    $"{reader["SoftwareVersionMajor"]}.{reader["SoftwareVersionMinor"]}.{reader["SoftwareVersionBuild"]}",
                    Convert.ToInt32(reader["Position"]));
        }
        return latest ?? throw new InvalidDataException();
    }

    public async Task Restore(TempDb db, string path, int position)
    {
        using var location = new SqlCommand("""
            SELECT COALESCE(CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultDataPath')),
                LEFT(physical_name,LEN(physical_name)-CHARINDEX('\',REVERSE(physical_name))+1))
            FROM sys.master_files WHERE database_id=1 AND file_id=1
            """, connection);
        var directory = (string)(await location.ExecuteScalarAsync() ?? throw new InvalidOperationException());
        using var list = Command("RESTORE FILELISTONLY FROM DISK=@path WITH FILE=@position", path, position);
        using var cmd = Command("", path, position);
        cmd.Parameters.Add("@db", SqlDbType.NVarChar, 128).Value = db.Name;
        var moves = new List<string>();
        using (var files = await list.ExecuteReaderAsync())
        {
            while (await files.ReadAsync())
            {
                var i = moves.Count;
                var extension = files["Type"] switch
                {
                    "D" => i == 0 ? ".mdf" : ".ndf", "L" => ".ldf",
                    "S" or "F" => "", _ => throw new InvalidDataException()
                };
                cmd.Parameters.Add($"@logical{i}", SqlDbType.NVarChar, 128).Value = files["LogicalName"];
                cmd.Parameters.Add($"@file{i}", SqlDbType.NVarChar, 4000).Value =
                    Path.Combine(directory, $"{db.Name}_{i}{extension}");
                // MOVE requires literal names. Quote bound values on the server.
                moves.Add($"N', MOVE N''' + REPLACE(@logical{i},'''','''''') + N''' TO N''' + REPLACE(@file{i},'''','''''') + N''''");
            }
        }
        if (moves.Count == 0) throw new InvalidDataException();
        cmd.CommandText = $"""
            IF DB_ID(@db) IS NOT NULL
            BEGIN
                RAISERROR('Target exists', 16, 1);
                RETURN;
            END;
            DECLARE @sql nvarchar(max) = CAST(N'RESTORE DATABASE ' AS nvarchar(max)) + QUOTENAME(@db)
                + N' FROM DISK=@source WITH FILE=@n, RECOVERY, REPLACE' + {string.Join(" + ", moves)};
            EXEC sys.sp_executesql @sql, N'@source nvarchar(4000), @n int', @source=@path, @n=@position;
            ALTER DATABASE [{db.Name}] SET AUTO_CLOSE OFF WITH ROLLBACK IMMEDIATE;
            ALTER DATABASE [{db.Name}] SET READ_ONLY WITH ROLLBACK IMMEDIATE;
            IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = @db AND is_read_only = 1)
            BEGIN
                RAISERROR('Read only required', 16, 1);
                RETURN;
            END;
            """;
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task Drop(TempDb db)
    {
        using var cmd = new SqlCommand($"""
            IF DB_ID(@db) IS NOT NULL
            BEGIN
                IF NOT EXISTS (SELECT 1 FROM sys.master_files WHERE database_id=DB_ID(@db)
                    AND RIGHT(physical_name,LEN(@suffix))=@suffix)
                BEGIN
                    RAISERROR('Unexpected database files', 16, 1);
                    RETURN;
                END;
                IF DATABASEPROPERTYEX(@db,'Status')='ONLINE'
                    ALTER DATABASE [{db.Name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{db.Name}];
            END
            """, connection);
        cmd.Parameters.AddWithValue("@db", db.Name);
        cmd.Parameters.AddWithValue("@suffix", @"\" + db.Name + "_0.mdf");
        await cmd.ExecuteNonQueryAsync();
    }
}
