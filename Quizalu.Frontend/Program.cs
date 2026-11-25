using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Quizalu.Frontend;
using Quizalu.Frontend.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

var hostUri = new Uri(builder.HostEnvironment.BaseAddress);
var apiUrl = $"{hostUri.Scheme}://{hostUri.Host}:5000/api/";

builder.Services.AddScoped<IBrowserLocalStorage, LocalStorageService>();
builder.Services.AddTransient<JwtAuthorizationMessageHandler>();
builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(apiUrl) });

builder.Services.AddScoped<AuthenticationStateProvider, CustomAuthStateProvider>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<QuizApiService>();
builder.Services.AddScoped<SoundService>();

builder.Services.AddAuthorizationCore();

await builder.Build().RunAsync();
