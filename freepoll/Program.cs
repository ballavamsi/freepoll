using freepoll.Auth;
using freepoll.Mapping;
using freepoll.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi;
using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace freepoll
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // --- services -----------------------------------------------------

            // FREEPOLL_ALLOWED_ORIGINS: comma-separated list, e.g.
            // "https://flashsurvey.netlify.app,http://localhost:4200".
            // Unset keeps the previous allow-any behaviour so local work is not
            // broken, but it should be set wherever this is actually deployed.
            var allowedOrigins = (Environment.GetEnvironmentVariable("FREEPOLL_ALLOWED_ORIGINS") ?? string.Empty)
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(o => o.Trim())
                .Where(o => o.Length > 0)
                .ToArray();

            builder.Services.AddCors(c =>
            {
                c.AddPolicy("AllowOrigin", options =>
                {
                    if (allowedOrigins.Length > 0)
                    {
                        options.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
                    }
                    else
                    {
                        options.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
                    }
                });
            });

            // Typed HttpClient so provider verification reuses pooled connections
            // instead of creating a socket per login.
            builder.Services.AddHttpClient<ISocialTokenVerifier, SocialTokenVerifier>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(10);
            });

            builder.Services.AddControllers();
            builder.Services.AddSwaggerGen(c =>
            {
                c.SwaggerDoc("v1", new OpenApiInfo { Title = "FreePoll", Version = "v1" });
                var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
                var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
                if (File.Exists(xmlPath))
                {
                    c.IncludeXmlComments(xmlPath);
                }
            });

            var connstring = Environment.GetEnvironmentVariable("FREEPOLLMYSQL");
            if (string.IsNullOrWhiteSpace(connstring))
            {
                // Previously this was passed to UseMySQL as null and surfaced as an
                // obscure failure on the first query instead of at startup.
                throw new InvalidOperationException(
                    "FREEPOLLMYSQL is not set. It must contain the MySQL connection string.");
            }

            builder.Services.AddDbContext<FreePollDBContext>(options => options.UseMySQL(connstring));
            builder.Services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
            // Mapperly generates a plain class with no state, so a singleton is fine.
            builder.Services.AddSingleton<FreePollMapper>();
            builder.Services.AddMemoryCache(options =>
            {
                options.ExpirationScanFrequency = TimeSpan.FromMinutes(1);
            });

            // --- pipeline -----------------------------------------------------

            var app = builder.Build();

            if (app.Environment.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }

            app.UseSwagger();
            app.UseSwaggerUI(c =>
            {
                c.SwaggerEndpoint("/swagger/v1/swagger.json", "Freepoll API");
            });

            //app.UseHttpsRedirection();
            app.UseCors("AllowOrigin");
            app.UseRouting();
            app.UseAuthorization();
            app.MapControllers();

            app.Run();
        }
    }
}
