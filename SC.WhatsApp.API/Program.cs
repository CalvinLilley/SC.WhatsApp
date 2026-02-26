using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using SC.WhatsApp.API;
using SC.WhatsApp.Data.Repositories;
using Solutus.WhatsApp.Api.Core.Services;
using Solutus.WhatsApp.Api.Providers.Meta.Services;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

var connectorSecret = builder.Configuration["Connector:SharedSecret"]
    ?? throw new InvalidOperationException("Connector:SharedSecret is required.");

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/connector"))
            {
                context.Token = accessToken;
            }

            return Task.CompletedTask;
        }
    };

    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = false,
        ValidateAudience = false,
        ValidateLifetime = false,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(connectorSecret))
    };
});

builder.Services.AddAuthorization();
builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddHttpClient<IWhatsAppSender, MetaWhatsAppSender>();
builder.Services.AddScoped<IBotOrchestrator, BotOrchestrator>();
builder.Services.AddSingleton<IInboundMapper, MetaInboundMapper>();
builder.Services.AddSingleton<IMessageDeduplicator, MessageDeduplicator>();
builder.Services.AddMemoryCache();

var dbConnectionString = builder.Configuration.GetConnectionString("WhatsAppDb")
    ?? throw new InvalidOperationException("ConnectionStrings:WhatsAppDb is required.");

builder.Services.AddSingleton<IDbConnectionFactory>(_ => new SqlDbConnectionFactory(dbConnectionString));
builder.Services.AddScoped<IWhatsAppLineRepository, WhatsAppLineRepository>();
builder.Services.AddScoped<ISessionRepository, SessionRepository>();
builder.Services.AddScoped<ISessionAccountRepository, SessionAccountRepository>();
builder.Services.AddScoped<IMessageLogRepository, MessageLogRepository>();
builder.Services.AddScoped<IAuthAuditRepository, AuthAuditRepository>();

builder.Services.AddSignalR()
    .AddJsonProtocol(o =>
    {
        o.PayloadSerializerOptions.PropertyNameCaseInsensitive = true;
    });
builder.Services.AddSingleton<IConnectorRegistry, InMemoryConnectorRegistry>();
builder.Services.AddSingleton<IConnectorClient, ConnectorClient>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapHub<ConnectorHub>("/hubs/connector");
app.UseHttpsRedirection();
app.UseMiddleware<MetaSignatureVerificationMiddleware>();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
