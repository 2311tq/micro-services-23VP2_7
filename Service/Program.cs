using Confluent.Kafka;
using Microsoft.OpenApi.Models;
using Prometheus;
using Service.Models;
using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Text.Json;


Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.InputEncoding = System.Text.Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);


builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Money Service",
        Version = "v1"
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options => 
    {
        options.SaveToken = true; 
        options.TokenValidationParameters = new()
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,

            ValidIssuer = "auth",
            ValidAudience = "api",

            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes("KEY_KEY_KEY_KEY_KEY123456789_abcdefg_KEY"))
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = "localhost:6379"; 
    options.InstanceName = "service1:";
});
builder.Services.AddSingleton<IProducer<Null, string>>(_ =>
{
    var config = new ProducerConfig
    {
        BootstrapServers = "127.0.0.1:9092"
    };

    return new ProducerBuilder<Null, string>(config).Build();
});


builder.Services.AddHostedService<MoneyConsumer>();

var app = builder.Build();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "MoneyAPI V1");
        c.RoutePrefix = "swagger";
    });
}
var uptimeTimer = Stopwatch.StartNew();

var uptimeMetric = Metrics.CreateGauge("service_uptime_seconds", "");
var activeRequests = Metrics.CreateGauge("active_requests", "");
Metrics.CreateCounter(
    "money_validation_requests_total",
    "??????? ???????? ?????");
Metrics.CreateCounter(
    "money_validation_failed_total",
    "?????????? ???????? ?????");

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();

    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Money Service V1");
        c.RoutePrefix = "swagger";
    });
}

app.UseHttpMetrics();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapMetrics();

app.MapControllers();

app.Run();
public partial class Program { }
