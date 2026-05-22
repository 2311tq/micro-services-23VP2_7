using Confluent.Kafka;
using Prometheus;
using Service.Models;
using System.Diagnostics;


Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.InputEncoding = System.Text.Encoding.UTF8;
var builder = WebApplication.CreateBuilder(args);


builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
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

var uptimeTimer = Stopwatch.StartNew();

var uptimeMetric = Metrics.CreateGauge("service_uptime_seconds", "");
var activeRequests = Metrics.CreateGauge("active_requests", "");
Metrics.CreateCounter(
    "money_validation_requests_total",
    "??????? ???????? ?????");
Metrics.CreateCounter(
    "money_validation_failed_total",
    "?????????? ???????? ?????");

app.UseHttpMetrics();

app.Use(async (context, next) =>
{
    activeRequests.Inc();
    var sw = Stopwatch.StartNew();

    uptimeMetric.Set(uptimeTimer.Elapsed.TotalSeconds);

    try
    {
        await next();
    }
    finally
    {
        sw.Stop();
        activeRequests.Dec();
    }
});

app.MapMetrics();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthorization();
app.MapControllers();

app.Run();
