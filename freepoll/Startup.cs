using freepoll.Auth;
using freepoll.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi.Models;
using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace freepoll
{
    public class Startup
    {
        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        public IConfiguration Configuration { get; }

        // This method gets called by the runtime. Use this method to add services to the container.
        public void ConfigureServices(IServiceCollection services)
        {
            // FREEPOLL_ALLOWED_ORIGINS: comma-separated list, e.g.
            // "https://flashsurvey.netlify.app,http://localhost:4200".
            // Unset keeps the previous allow-any behaviour so local work is not
            // broken, but it should be set wherever this is actually deployed.
            var allowedOrigins = (Environment.GetEnvironmentVariable("FREEPOLL_ALLOWED_ORIGINS") ?? string.Empty)
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(o => o.Trim())
                .Where(o => o.Length > 0)
                .ToArray();

            services.AddCors(c =>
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
            services.AddHttpClient<ISocialTokenVerifier, SocialTokenVerifier>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(10);
            });

            services.AddControllers();
            services.AddSwaggerGen(c =>
            {
                c.SwaggerDoc("v1", new OpenApiInfo { Title = "FreePoll", Version = "v1" });
                var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
                var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
                c.IncludeXmlComments(xmlPath);
            });

            var connstring = Environment.GetEnvironmentVariable("FREEPOLLMYSQL");
            services.AddDbContext<FreePollDBContext>(options =>
            {
                options.UseMySQL(connstring);
            });
            services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
            services.AddAutoMapper(typeof(Startup));
            services.AddMemoryCache(options =>
            {
                options.ExpirationScanFrequency = TimeSpan.FromMinutes(1);
            });
        }

        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }

            app.UseSwagger();

            // Enable middleware to serve swagger-ui (HTML, JS, CSS, etc.),
            // specifying the Swagger JSON endpoint.
            app.UseSwaggerUI(c =>
            {
                c.SwaggerEndpoint("/swagger/v1/swagger.json", "Freepoll API");
            });

            //app.UseHttpsRedirection();
            app.UseCors("AllowOrigin");
            app.UseRouting();

            app.UseAuthorization();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
            });
        }
    }
}