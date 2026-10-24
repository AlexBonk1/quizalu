using System.Data.Common;
using ErrorOr;
namespace Quizalu.Server.Abstractions;

public interface IDbConnectionService
{
    Task<DbConnection> CreateConnectionAsync();
}