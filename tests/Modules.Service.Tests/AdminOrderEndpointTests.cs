using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Common.Infrastructure;
using FluentValidation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Modules.Service.Contracts;
using Modules.Service.Domain.Enum;
using Modules.Service.Infrastructure.Persistence;
using Modules.Service.Messaging;
using CatalogService = Modules.Service.Domain.Service;

namespace Modules.Service.Tests;

public sealed class AdminOrderEndpointTests
{
    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Customer", HttpStatusCode.Forbidden)]
    public async Task OrderCreationRequiresAnAdminRole(string? role, HttpStatusCode expectedStatus)
    {
        await using WebApplication app = await StartApplication();
        using HttpClient client = CreateClient(app, role);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/services/admin/orders",
            new CreateAdminOrderDto("Ügyfél", "ugyfel@example.com", "+36301234567", false, 1, null, null, null));

        Assert.Equal(expectedStatus, response.StatusCode);
        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
        Assert.Empty(scope.ServiceProvider.GetRequiredService<ServiceDbContext>().Orders);
    }

    [Theory]
    [InlineData("Admin", false)]
    [InlineData("SuperAdmin", true)]
    public async Task AdminRolesCanCreateAndReadOrders(string role, bool isCustomOrder)
    {
        await using WebApplication app = await StartApplication();
        using HttpClient client = CreateClient(app, role);
        var dto = new CreateAdminOrderDto("Ügyfél", "ugyfel@example.com", "+36301234567",
            isCustomOrder, isCustomOrder ? null : 1, isCustomOrder ? 52500.5m : 1m,
            isCustomOrder ? "Egyedi kutatás" : null, "Megjegyzés");

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/services/admin/orders", dto);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        HttpResponseMessage details = await client.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);
        using JsonDocument body = await JsonDocument.ParseAsync(await details.Content.ReadAsStreamAsync());
        Assert.Equal(isCustomOrder ? 52500.5m : 108000m, body.RootElement.GetProperty("price").GetDecimal());
        Assert.Equal(isCustomOrder, body.RootElement.GetProperty("isCustomOrder").GetBoolean());
        Assert.Equal("Megjegyzés", body.RootElement.GetProperty("message").GetString());
    }

    private static async Task<WebApplication> StartApplication()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddAuthentication("LocalTest")
            .AddScheme<AuthenticationSchemeOptions, LocalTestAuthenticationHandler>("LocalTest", options => options.ClaimsIssuer = "LocalTest");
        builder.Services.AddAuthorization();
        builder.Services.AddMediatR(config => config.RegisterServicesFromAssembly(typeof(ServiceModule).Assembly));
        builder.Services.AddValidatorsFromAssemblyContaining<CreateAdminOrderValidator>();
        string databaseName = Guid.NewGuid().ToString();
        builder.Services.AddDbContext<ServiceDbContext>(options => options.UseInMemoryDatabase(databaseName));
        builder.Services.AddSingleton<Common.SharedKernel.DomainEvents.IDomainEventsDispatcher>(NullDomainEventsDispatcher.Instance);

        WebApplication app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapServiceEndpoints();
        await app.StartAsync();

        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
        ServiceDbContext context = scope.ServiceProvider.GetRequiredService<ServiceDbContext>();
        var service = CatalogService.Create("Családfakutatás", "Rövid", "Leírás", "csaladfa", 108000m, 1, ServiceStatusCode.Active);
        context.Services.Add(service);
        await context.SaveChangesAsync();
        return app;
    }

    private static HttpClient CreateClient(WebApplication app, string? role)
    {
        var client = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = new Uri(app.Urls.Single()) };
        if (role is not null) client.DefaultRequestHeaders.Add("X-Local-Test-Role", role);
        return client;
    }

    private sealed class LocalTestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            string role = Request.Headers["X-Local-Test-Role"].ToString();
            if (string.IsNullOrEmpty(role)) return Task.FromResult(AuthenticateResult.NoResult());
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, "local-test"), new Claim(ClaimTypes.Role, role)], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
