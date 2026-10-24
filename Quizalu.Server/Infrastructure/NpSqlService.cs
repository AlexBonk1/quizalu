using System.Data;
using System.Data.Common;
using ErrorOr;
using Quizalu.Server.Abstractions;

namespace Quizalu.Server.Infrastructure;

public class NpSqlService : IDbConnectionService
{
    private readonly string _connectionString;
    private readonly ILogger<NpSqlService> _logger;

    public NpSqlService(string connectionString, ILogger<NpSqlService> logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    public async Task<DbConnection> CreateConnectionAsync()
    {
        DbConnection connection = new Npgsql.NpgsqlConnection(_connectionString);        
        await connection.OpenAsync();
        _logger.LogInformation("Database connection opened successfully.");
        return connection;
    }  

    // Add methods to interact with the database using _connectionString
}