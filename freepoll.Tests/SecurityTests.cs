using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Linq;
using System.Threading.Tasks;
using freepoll.Auth;
using freepoll.Common;
using freepoll.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace freepoll.Tests
{
    // Fake provider check: every social credential is rejected.
    internal sealed class RejectingVerifier : ISocialTokenVerifier
    {
        public Task<SocialIdentity> VerifyAsync(string platform, string token) => Task.FromResult<SocialIdentity>(null);
    }

    public class SecurityTests : IClassFixture<ApiFactory>
    {
        private readonly ApiFactory _factory;
        public SecurityTests(ApiFactory factory) => _factory = factory;

        private HttpClient Client() => _factory.CreateClient();

        [Fact]
        public async Task StatusPut_WithoutSession_IsUnauthorized()
        {
            var body = new StringContent("{\"statusid\":99,\"statusname\":\"x\"}", Encoding.UTF8, "application/json");
            var res = await Client().PutAsync("/api/status", body);
            Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        }

        [Fact]
        public async Task StatusDelete_WithoutSession_IsUnauthorized()
        {
            var res = await Client().DeleteAsync("/api/status/1");
            Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        }

        [Fact]
        public async Task StatusPut_WithForgedSessionToken_IsUnauthorized()
        {
            var client = Client();
            client.DefaultRequestHeaders.Add(Constants.UserToken, "not-a-real-token");
            var body = new StringContent("{\"statusid\":99,\"statusname\":\"x\"}", Encoding.UTF8, "application/json");
            var res = await client.PutAsync("/api/status", body);
            Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        }

        [Fact]
        public async Task Login_WhenProviderRejectsCredential_IsUnauthorized()
        {
            var json = "{\"platformdetail\":{\"platform\":\"google\",\"token\":\"forged\"}}";
            var res = await Client().PostAsync("/api/user/login", new StringContent(json, Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        }

        [Fact]
        public async Task Logout_EndsSession()
        {
            const string token = "session-to-end";
            using (var scope = _factory.Services.CreateScope())
            {
                var cache = scope.ServiceProvider.GetRequiredService<IMemoryCache>();
                cache.Set(token, new User { Userid = 1, UserGuid = token, Name = "t", Email = "t@example.com" });
            }

            var client = Client();
            client.DefaultRequestHeaders.Add(Constants.UserToken, token);

            var before = await client.GetAsync("/api/poll/user/pagenumber/0/pagesize/5");
            Assert.NotEqual(HttpStatusCode.Unauthorized, before.StatusCode);

            var logout = await client.PostAsync("/api/user/logout", null);
            Assert.Equal(HttpStatusCode.OK, logout.StatusCode);

            var after = await client.GetAsync("/api/poll/user/pagenumber/0/pagesize/5");
            Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
        }
    }


    public class OwnershipTests : IClassFixture<ApiFactory>
    {
        private readonly ApiFactory _factory;
        public OwnershipTests(ApiFactory factory) => _factory = factory;

        [Fact]
        public async Task User_CannotDeleteAnotherUsersPoll()
        {
            const string token = "user-one-session";
            int pollId = 9001;
            using (var scope = _factory.Services.CreateScope())
            {
                var cache = scope.ServiceProvider.GetRequiredService<IMemoryCache>();
                cache.Set(token, new User { Userid = 1, UserGuid = token, Name = "one", Email = "one@example.com" });
                var db = scope.ServiceProvider.GetRequiredService<FreePollDBContext>();
                db.Poll.Add(new Poll { PollId = pollId, CreatedBy = 2, StatusId = 1, PollGuid = "owned-by-two", Name = "two" });
                db.SaveChanges();
            }

            var client = _factory.CreateClient();
            client.DefaultRequestHeaders.Add(Constants.UserToken, token);
            var res = await client.DeleteAsync($"/api/poll/delete/{pollId}");
            Assert.NotEqual(HttpStatusCode.OK, res.StatusCode);

            using var check = _factory.Services.CreateScope();
            var stored = check.ServiceProvider.GetRequiredService<FreePollDBContext>().Poll.Single(p => p.PollId == pollId);
            Assert.Equal(1, stored.StatusId);
        }
    }

    public class LoginRateLimitTests : IClassFixture<ApiFactory>
    {
        private readonly ApiFactory _factory;
        public LoginRateLimitTests(ApiFactory factory) => _factory = factory;

        [Fact]
        public async Task Login_IsRateLimitedAfterTenAttempts()
        {
            var client = _factory.CreateClient();
            var json = "{\"platformdetail\":{\"platform\":\"google\",\"token\":\"forged\"}}";
            HttpStatusCode last = HttpStatusCode.OK;
            for (int i = 0; i < 11; i++)
            {
                var res = await client.PostAsync("/api/user/login", new StringContent(json, Encoding.UTF8, "application/json"));
                last = res.StatusCode;
            }
            Assert.Equal(HttpStatusCode.TooManyRequests, last);
        }
    }

    public class ApiFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Program reads this at startup; MySQL is never contacted because the DbContext is swapped below.
            System.Environment.SetEnvironmentVariable("FREEPOLLMYSQL", "server=unused;database=unused");
            builder.UseEnvironment("Development");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DbContextOptions<FreePollDBContext>>();
                services.RemoveAll<Microsoft.EntityFrameworkCore.Infrastructure.IDbContextOptionsConfiguration<FreePollDBContext>>();
                services.AddDbContext<FreePollDBContext>(o => o.UseInMemoryDatabase("freepoll-tests"));
                services.RemoveAll<ISocialTokenVerifier>();
                services.AddSingleton<ISocialTokenVerifier, RejectingVerifier>();
            });
        }
    }
}
