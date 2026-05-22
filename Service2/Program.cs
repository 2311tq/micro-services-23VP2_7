using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;
using Prometheus;
using Service.Models;
using System.Diagnostics;
using WebAPIApp.Models;
var builder = WebApplication.CreateBuilder(args);

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.InputEncoding = System.Text.Encoding.UTF8;
// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddStackExchangeRedisCache(options => {
    options.Configuration = "localhost:6379";
    options.InstanceName = "service2";
});
builder.Services.AddHttpClient();
builder.Services.AddSingleton<IProducer<Null, string>>(sp =>
{
    var config = new ProducerConfig
    {
        BootstrapServers = "127.0.0.1:9092"
    };

    return new ProducerBuilder<Null, string>(config)
        .Build();
});
builder.Services.AddHostedService<UserValidationConsumer>();


var app = builder.Build();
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
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}



app.UseAuthorization();

app.MapControllers();

app.Run();

