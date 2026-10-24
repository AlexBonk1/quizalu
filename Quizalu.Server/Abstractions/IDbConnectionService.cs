using System.Data;
using ErrorOr;
namespace Quizalu.Server.Abstractions;

public interface IDbConnectionService
{
    Task<ErrorOr<IDbConnection>> GetOpenConnectionAsync();
}