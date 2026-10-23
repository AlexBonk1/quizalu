using Quizalu.Server.Domain.Services;
namespace Quizalu.Server.Extensions;
public static class DIextensions
{
    public static void AddDomainServices(this IServiceCollection services)
    {
        services.AddScoped<IAnswerCheckerService, AnswerCheckerService>();
        services.AddScoped<IAnswerNormalizerService, AnswerNormalizerService>();
    }
}