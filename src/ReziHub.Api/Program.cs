using Microsoft.EntityFrameworkCore;
using ReziHub.Api.Common.Mediator;
using ReziHub.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddCustomMediator(typeof(Program).Assembly);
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
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.UseOutputCache();
app.MapControllers();

app.Run();
