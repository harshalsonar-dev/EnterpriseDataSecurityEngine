using System.Data;
using Microsoft.Data.SqlClient;

namespace EnterpriseDataSecurityEngine.DataAccess;

/// <summary>
/// Shared ADO.NET helpers enforcing explicit SqlDbType parameter binding (never AddWithValue)
/// and null-safe SqlDataReader extraction.
/// </summary>
internal static class SqlParameterHelper
{
    public static SqlParameter CreateInt(string name, int? value)
    {
        return new SqlParameter(name, SqlDbType.Int)
        {
            Value = value.HasValue ? value.Value : DBNull.Value
        };
    }

    public static SqlParameter CreateNVarChar(string name, string? value, int size)
    {
        return new SqlParameter(name, SqlDbType.NVarChar, size)
        {
            Value = value is null ? DBNull.Value : value
        };
    }

    public static SqlParameter CreateIntOutput(string name)
    {
        return new SqlParameter(name, SqlDbType.Int)
        {
            Direction = ParameterDirection.Output
        };
    }

    public static SqlParameter CreateBigIntOutput(string name)
    {
        return new SqlParameter(name, SqlDbType.BigInt)
        {
            Direction = ParameterDirection.Output
        };
    }

    public static string GetString(this SqlDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ordinal) ? string.Empty : reader.GetString(ordinal);
    }

    public static string? GetNullableString(this SqlDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }

    public static int GetInt32(this SqlDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.GetInt32(ordinal);
    }

    public static int? GetNullableInt32(this SqlDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ordinal) ? null : reader.GetInt32(ordinal);
    }

    public static long GetInt64(this SqlDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.GetInt64(ordinal);
    }

    public static bool GetBoolean(this SqlDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.GetBoolean(ordinal);
    }

    public static DateTime GetDateTime(this SqlDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.GetDateTime(ordinal);
    }

    public static DateTime? GetNullableDateTime(this SqlDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);
    }
}
