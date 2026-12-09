using Confluent.Kafka;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using MongoDB.Driver;
using Ocelot.Values;
using Prometheus;
using Service.Models;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using WebAPIApp.GraphQL;
using WebAPIApp.Models;
var builder = WebApplication.CreateBuilder(args);

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.InputEncoding = System.Text.Encoding.UTF8;
// Add services to the container.
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    });
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "User Service V1",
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
            new string[] {}
        }
    });
});
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new()
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,

            ValidIssuer = "auth",
            ValidAudience = "api",

            IssuerSigningKey =
                new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(
                        "KEY_KEY_KEY_KEY_KEY123456789_abcdefg_KEY"))
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddHttpClient("MoneyService", client =>
{
    client.BaseAddress = new Uri("http://money-service:8080/");
});

builder.Services.AddStackExchangeRedisCache(options => {
    options.Configuration = "redis:6379";
    options.InstanceName = "service2";
});
builder.Services.AddSingleton<IProducer<Null, string>>(sp =>
{
    var config = new ProducerConfig
    {
        BootstrapServers = "kafka:9092"
    };

    return new ProducerBuilder<Null, string>(config)
        .Build();
});
builder.Services.AddSingleton<IMongoCollection<User>>(sp =>
{
    var client = new MongoClient("mongodb://mongodb:27017");
    var database = client.GetDatabase("Numismatic_Club");

    return database.GetCollection<User>("Users");
});
builder.Services.AddHostedService<UserValidationConsumer>();
builder.Services.AddHttpContextAccessor();
builder
    .AddGraphQL()
    .AddAuthorization()
    .AddQueryType<Query>()
     .AddDataLoader<DataLoader>();


var app = builder.Build();

    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "UserAPI V1");
        c.RoutePrefix = "swagger";
    });

var uptimeTimer = Stopwatch.StartNew();

var uptimeMetric = Metrics.CreateGauge(
    "service_uptime_seconds2",
    "");
var RequestLatency =
    Metrics.CreateSummary(
        "api_request_duration_seconds2",
        ""
     );
Metrics.CreateCounter(
    "user_create_requests_total",
    "????? ???????? ?? ???????? ????????????");
Metrics.CreateCounter(
    "kafka_user_validation_requests_total",
    "????????? ???????????? ? Kafka");
Metrics.CreateCounter(
    "users_created_total",
    "??????? ????????? ????????????");




app.UseHttpMetrics();

app.Use(async (context, next) =>
{
   
    var sw = Stopwatch.StartNew();


    uptimeMetric.Set(uptimeTimer.Elapsed.TotalSeconds);

    try
    {
        await next();
    }
   
    finally
    {
        sw.Stop();
        var method = context.Request.Method;
        var path = context.Request.Path;
        RequestLatency.Observe(sw.Elapsed.TotalSeconds);
      
    }
});

app.MapMetrics();

// Configure the HTTP request pipeline.




app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapGraphQL("/graphql");

app.Run();
public partial class Program { }

