using Ocelot.DependencyInjection;
using Ocelot.Middleware;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddOcelot(builder.Configuration);

builder.Configuration.AddJsonFile(
    "routes.json",
    optional: false,
    reloadOnChange: true);


var app = builder.Build();



await app.UseOcelot();

app.Run();