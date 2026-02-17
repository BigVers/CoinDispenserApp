using CoinDispenser_ApiLayer.Middleware;
using CoinDispenser_BusinessLayer.Interfaces;
using CoinDispenser_BusinessLayer.Services;
using CoinDispenser_InfrastructureLayer.DbContext;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();

// Add DbContext with SQL Server
builder.Services.AddDbContext<CoinDispenserDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
// Register HttpClient
builder.Services.AddHttpClient();
// Register Business Layer services
builder.Services.AddScoped<ICoinDispenserService, CoinDispenserService>();
//Cross-Origin Resource Sharing (CORS) - controls which domain can access the API
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowWebUI", policy =>
    {
        policy.WithOrigins( "https://localhost:7016", "https://localhost:7225") // Your web UI
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });
});


builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Coin Dispenser API",
        Version = "v1",
        Description = "API for calculating minimum coins needed for change"
    });

    // Add API Key authentication to Swagger
    c.AddSecurityDefinition("ApiKey", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Description = "API Key authentication. Enter your API key in the field below.",
        Name = "X-API-Key",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        Scheme = "ApiKeyScheme"
    });

    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "ApiKey"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Coin Dispenser API v1");
    });
}

// Updated middleware to use IHeaderDictionary.Append instead of Add to avoid ASP0019 diagnostic
app.Use(async (context, next) =>
{
    // Prevent clickjacking attacks
    context.Response.Headers.Append("X-Frame-Options", "DENY");

    // Prevent MIME type sniffing
    context.Response.Headers.Append("X-Content-Type-Options", "nosniff");

    // Enable XSS protection
    context.Response.Headers.Append("X-XSS-Protection", "1; mode=block");

    // Referrer policy
    context.Response.Headers.Append("Referrer-Policy", "no-referrer");

    // Content Security Policy - basic policy for API
    context.Response.Headers.Append("Content-Security-Policy", "default-src 'self'");

    await next();
});


app.UseHttpsRedirection();

app.UseCors("AllowWebUI");

app.UseMiddleware<ApiKeyAuthenticationMiddleware>();

app.UseAuthorization();

app.MapControllers();

app.Run();
