using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using ReziHub.Api.Common.Mediator;
using ReziHub.Api.Infrastructure;
using ReziHub.Api.Infrastructure.Auth;
using ReziHub.Api.Infrastructure.OpenApi;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<ApiKeySecurityTransformer>();
    options.AddOperationTransformer<ApiKeySecurityTransformer>();
});
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddCustomMediator(typeof(Program).Assembly);
builder.Services.AddAuthentication(ApiKeyAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(
        ApiKeyAuthenticationHandler.SchemeName,
        _ => { });
builder.Services.AddAuthorization();
builder.Services.AddOutputCache(options =>
{
    options.AddPolicy("StatisticsPolicy", policy =>
        policy.Expire(TimeSpan.FromMinutes(10))
              .Tag("statistics"));
});

var app = builder.Build();

await DbSeeder.SeedAsync(app.Services);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
    {
        options.WithTitle("ReziHub API")
               .AddPreferredSecuritySchemes([ApiKeyAuthenticationHandler.SchemeName]);
    });
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseOutputCache();
app.MapControllers();

app.Run();
