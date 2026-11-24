using System.Data;
using Microsoft.Data.SqlClient;

namespace Patrol.Data;

/// <summary>Creates SQL Server connections for the repositories.</summary>
public sealed class SqlConnectionFactory(string connectionString)
{
    public IDbConnection Create() => new SqlConnection(connectionString);
}
