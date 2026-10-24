using Quizalu.Server.Domain.Services;
using Quizalu.Server.Extensions;
using Microsoft.AspNetCore.Mvc;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Hubs;
using Quizalu.Server.Features.Users;
using Quizalu.Server.Features.Categories;
using FluentValidation;
var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi

//domain services
builder.Services.AddDomainServices();

builder.Services.AddApplication();
builder.Services.AddRepositories();
builder.AddInfrastructureServices();

builder.ApplyMigrations();


builder.Services.AddOpenApi();
builder.Services.AddSwaggerGen();
builder.Services.AddEndpointsApiExplorer();

builder.Logging.ClearProviders();
builder.Logging.AddConsole();

builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly);
builder.Services.AddSignalR();



// builder.Services.AddCors(options =>
// {
//     options.AddPolicy(name: FrontendCorsPolicy,
//                       policy  =>
//                       {
//                           policy.WithOrigins("http://localhost:4200", "https://localhost:4200")
//                            .AllowAnyHeader()
//                             .AllowAnyMethod()
//                                .AllowCredentials() 
//               .SetIsOriginAllowedToAllowWildcardSubdomains();
// });
// });


var app = builder.Build();



using(var scope = app.Services.CreateScope())
{
    var connectionService = scope.ServiceProvider.GetRequiredService<IDbConnectionService>();
    using var connectionResult = await connectionService.CreateConnectionAsync();   
}
// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapPost("/stemming", ([FromQuery] string word, IAnswerNormalizerService normalizer) => {
        
    return normalizer.Normalize(word);
});


app.MapEndpoints();

app.MapHub<GameHub>("/hubs/game");

// app.MapQuestionEndpoints();
// app.MapUserEndpoints();
// app.MapCategoryEndpoints();

app.UseHttpsRedirection();


if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.MapGet("/", async (context) => context.Response.Redirect("/swagger"));
}


app.Run();