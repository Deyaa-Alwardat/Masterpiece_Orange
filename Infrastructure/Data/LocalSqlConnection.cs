using Microsoft.Data.SqlClient;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Data;

// A default SQL Server instance on this Windows machine needs no network transport.
internal static class LocalSqlConnection
{
    internal static string? PreferSharedMemory(string? value, bool development, bool windows)
    {
        if (!development || !windows || string.IsNullOrWhiteSpace(value)) return value;
        var sql = new SqlConnectionStringBuilder(value);
        if (!sql.IntegratedSecurity || !new[] { "localhost", ".", "(local)", "127.0.0.1" }.Contains(sql.DataSource.Trim(), StringComparer.OrdinalIgnoreCase))
            return value;
        // Leave explicit transports, named instances and database selection alone.
        sql.DataSource = "lpc:localhost";
        return sql.ConnectionString;
    }
}
