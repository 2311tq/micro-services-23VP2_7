using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WebAPIApp.Models;



namespace WebAPIApp
{
    public class Startup
    {
        public void ConfigureServices(IServiceCollection services)
        {
            string con = "Server=localhost;Database=test_db;Trusted_Connection=True;";
           
            services.AddDbContext<MoneyContext>(options => options.UseSqlServer(con));

            services.AddControllers(); 
        }

        public void Configure(IApplicationBuilder app)
        {
            //Router router = new Router("routes.json");
            //app.Run(async (context) =>
            //{
            //    var content = await router.RouteRequest(context.Request);
            //    await context.Response.WriteAsync(await content.Content.ReadAsStringAsync());
            //});


            app.UseDeveloperExceptionPage();

            app.UseRouting();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers(); 
            });
        }
    }
}
