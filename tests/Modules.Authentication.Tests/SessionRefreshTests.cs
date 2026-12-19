using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Modules.Authentication.Domain;
using Modules.Authentication.Infrastructure.Persistence;

namespace Modules.Authentication.Tests;

public sealed class SessionRefreshTests
{
    [Fact]
    public async Task ExpiredAccessTokenCanBeRenewedWithoutLoggingInAgain()
    {
        await using WebApplication app = await StartApplication();
        using HttpClient client = CreateClient(app);
        AccessTokenResponse tokens = await Login(client);
        Clock(app).Advance(TimeSpan.FromMinutes(6));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/authentication/me")).StatusCode);
        client.DefaultRequestHeaders.Authorization = null;

        HttpResponseMessage response = await Refresh(client, tokens.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AccessTokenResponse renewed = (await response.Content.ReadFromJsonAsync<AccessTokenResponse>())!;
        Assert.NotEmpty(renewed.AccessToken);
        Assert.NotEmpty(renewed.RefreshToken);
        Assert.NotEqual(tokens.AccessToken, renewed.AccessToken);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", renewed.AccessToken);
        using JsonDocument user = await client.GetFromJsonAsync<JsonDocument>("/api/authentication/me")
            ?? throw new InvalidOperationException("Missing user response.");
        Assert.Equal("test-admin", user.RootElement.GetProperty("name").GetString());
        Assert.Equal("Admin", user.RootElement.GetProperty("roles")[0].GetString());
    }

    [Fact]
    public async Task ExpiredRefreshTokenRequiresANewLogin()
    {
        await using WebApplication app = await StartApplication();
        using HttpClient client = CreateClient(app);
        AccessTokenResponse tokens = await Login(client);
        Clock(app).Advance(TimeSpan.FromDays(8));

        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(client, tokens.RefreshToken)).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("invalid-token")]
    public async Task InvalidRefreshTokensAreRejected(string refreshToken)
    {
        await using WebApplication app = await StartApplication();
        using HttpClient client = CreateClient(app);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(client, refreshToken)).StatusCode);
    }

    [Fact]
    public async Task SecurityStampChangesInvalidateRefreshTokens()
    {
        await using WebApplication app = await StartApplication();
        using HttpClient client = CreateClient(app);
        AccessTokenResponse tokens = await Login(client);
        await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
        {
            UserManager<User> users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            User user = (await users.FindByNameAsync("test-admin"))!;
            Assert.True((await users.UpdateSecurityStampAsync(user)).Succeeded);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(client, tokens.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task DeletedUsersCannotRefreshTheirSession()
    {
        await using WebApplication app = await StartApplication();
        using HttpClient client = CreateClient(app);
        AccessTokenResponse tokens = await Login(client);
        await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
        {
            UserManager<User> users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            Assert.True((await users.DeleteAsync((await users.FindByNameAsync("test-admin"))!)).Succeeded);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(client, tokens.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task RenewedTokensUseCurrentRoles()
    {
        await using WebApplication app = await StartApplication();
        using HttpClient client = CreateClient(app);
        AccessTokenResponse tokens = await Login(client);
        await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
        {
            UserManager<User> users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            User user = (await users.FindByNameAsync("test-admin"))!;
            Assert.True((await users.RemoveFromRoleAsync(user, "Admin")).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, "SuperAdmin")).Succeeded);
        }

        HttpResponseMessage response = await Refresh(client, tokens.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AccessTokenResponse renewed = (await response.Content.ReadFromJsonAsync<AccessTokenResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", renewed.AccessToken);
        using JsonDocument userInfo = (await client.GetFromJsonAsync<JsonDocument>("/api/authentication/me"))!;
        Assert.Equal("SuperAdmin", userInfo.RootElement.GetProperty("roles")[0].GetString());
        Assert.Equal(1, userInfo.RootElement.GetProperty("roles").GetArrayLength());
    }

    [Fact]
    public async Task InvalidLoginCredentialsStillReturnUnauthorized()
    {
        await using WebApplication app = await StartApplication();
        using HttpClient client = CreateClient(app);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/authentication/login",
            new { UserName = "test-admin", Password = "wrong-password" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static async Task<WebApplication> StartApplication()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:CONNECTION_STRING"] = "Host=unused;Database=unused;Username=unused;Password=unused",
            ["APP:SuperAdmin:User"] = "test-admin",
            ["APP:SuperAdmin:Password"] = "TestPassword123",
            ["APP:SuperAdmin:Email"] = "admin@example.test"
        });
        builder.AddAuthentication();
        foreach (ServiceDescriptor descriptor in builder.Services.Where(service => service.ImplementationType == typeof(AuthenticationInitializer)).ToArray())
        {
            builder.Services.Remove(descriptor);
        }
        builder.Services.RemoveAll<AuthenticationDbContext>();
        builder.Services.RemoveAll<DbContextOptions<AuthenticationDbContext>>();
        builder.Services.RemoveAll<IDbContextOptionsConfiguration<AuthenticationDbContext>>();
        string databaseName = Guid.NewGuid().ToString();
        builder.Services.AddDbContext<AuthenticationDbContext>(options => options.UseInMemoryDatabase(databaseName));
        var clock = new TestTimeProvider();
        builder.Services.AddSingleton<TimeProvider>(clock);
        builder.Services.Configure<BearerTokenOptions>(IdentityConstants.BearerScheme, options =>
        {
            options.TimeProvider = clock;
            options.BearerTokenExpiration = TimeSpan.FromMinutes(5);
            options.RefreshTokenExpiration = TimeSpan.FromDays(7);
        });

        WebApplication app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapAuthenticationEndpoints();
        await app.StartAsync();
        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
        RoleManager<IdentityRole> roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        Assert.True((await roles.CreateAsync(new IdentityRole("Admin"))).Succeeded);
        Assert.True((await roles.CreateAsync(new IdentityRole("SuperAdmin"))).Succeeded);
        UserManager<User> users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var user = new User { UserName = "test-admin", Email = "admin@example.test", FirstName = "Test", LastName = "Admin" };
        Assert.True((await users.CreateAsync(user, "TestPassword123")).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, "Admin")).Succeeded);
        return app;
    }

    private static HttpClient CreateClient(WebApplication app) => new(new HttpClientHandler { UseProxy = false })
    {
        BaseAddress = new Uri(app.Urls.Single())
    };

    private static async Task<AccessTokenResponse> Login(HttpClient client)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/authentication/login",
            new { UserName = "test-admin", Password = "TestPassword123" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AccessTokenResponse>())!;
    }

    private static Task<HttpResponseMessage> Refresh(HttpClient client, string refreshToken) =>
        client.PostAsJsonAsync("/api/authentication/refresh", new RefreshRequest { RefreshToken = refreshToken });

    private static TestTimeProvider Clock(WebApplication app) => (TestTimeProvider)app.Services.GetRequiredService<TimeProvider>();

    private sealed class TestTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => _now;
        internal void Advance(TimeSpan amount) => _now += amount;
    }
}
