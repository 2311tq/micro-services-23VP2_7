using Confluent.Kafka;
using HotChocolate.AspNetCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Microsoft.OpenApi.Models;
using MongoDB.Driver;
using Prometheus;
using Service.Models;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using WebAPIApp.GraphQL;


Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.InputEncoding = System.Text.Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);




builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
<<<<<<< HEAD
        Title = "Money Service1",
=======
        Title = "Money Service7",
>>>>>>> 937e2668cfe4677a952272efd96057a2582c8922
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
builder.Services.AddHttpClient("UserService", client =>
{
    client.BaseAddress = new Uri("http://user-service:8080/");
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
    options.Configuration = "redis:6379"; 
    options.InstanceName = "service1:";
});
builder.Services.AddSingleton<IProducer<Null, string>>(_ =>
{
    var config = new ProducerConfig
    {
        BootstrapServers = "kafka:9092"
    };

    return new ProducerBuilder<Null, string>(config).Build();
});

builder.Services.AddSingleton<IMongoCollection<Money>>(sp =>
{
    var client = new MongoClient("mongodb://mongodb:27017");
    var database = client.GetDatabase("Numismatic_Club");

    return database.GetCollection<Money>("Money");
});


builder.Services.AddHostedService<MoneyConsumer>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient("UserService", client =>
{
    client.BaseAddress = new Uri("http://user-service:8080/");
});

builder
    .AddGraphQL()
    .AddAuthorization()
    .AddQueryType<Query>()
    .AddMutationType<Mutation>()
     .AddDataLoader<DataLoader>();


var app = builder.Build();

    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "MoneyAPI V1");
        c.RoutePrefix = "swagger";
    });

var uptimeTimer = Stopwatch.StartNew();

var RequestLatency =
    Metrics.CreateSummary(
        "api_request_duration_seconds2",
        ""
     );

var uptimeMetric = Metrics.CreateGauge("service_uptime_seconds", "");
var activeRequests = Metrics.CreateGauge("active_requests", "");
Metrics.CreateCounter(
    "money_validation_requests_total",
    "??????? ???????? ?????");
Metrics.CreateCounter(
    "money_validation_failed_total",
    "?????????? ???????? ?????");


    app.UseSwagger();

    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Money Service V1");
        c.RoutePrefix = "swagger";
    });


app.UseHttpMetrics();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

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

app.MapControllers();

app.MapGraphQL("/graphql");

app.Run();
public partial class Program { }
