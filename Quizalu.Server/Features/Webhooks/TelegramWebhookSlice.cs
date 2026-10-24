using ErrorOr;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Quizalu.Server.Features.Webhooks;

public static class TelegramWebhookSlice
{
    public record Request(long UpdateId, object Message);

    public static void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/webhooks/telegram", async (Request req) =>
        {
            return Results.Ok();
        });
    }
}
