using System.Globalization;
using Common.Application.Abstractions;
using Common.Contracts.IntegrationEvents;
using Common.Infrastructure;
using Common.SharedKernel.Common;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Modules.Service.Application.DomainEventHandlers;
using Modules.Service.Contracts;
using Modules.Service.Domain.DomainEvent;
using Modules.Service.Domain.Enum;
using Modules.Service.Infrastructure.Persistence;
using Modules.Service.Messaging;
using Order = Modules.Service.Domain.Order;
using CatalogService = Modules.Service.Domain.Service;

namespace Modules.Service.Tests;

public sealed class AdminOrderTests
{
    private static CreateAdminOrderDto ValidOrder => new(
        "Teszt Ügyfél", "ugyfel@example.com", "+36 30 123 4567", false, 1, null, null, "Megjegyzés");

    private static CatalogService Package() => CatalogService.Create(
        "Családfakutatás", "Rövid leírás", "Leírás", "csaladfakutatas", 108000m, 1,
        ServiceStatusCode.Active, originalPrice: 144000m);

    private static CatalogService CustomService() => CatalogService.Create(
        "Egyedi kutatás", "Rövid leírás", "Leírás", "egyedi-kutatas", 0m, 2,
        ServiceStatusCode.Active, isUniquePrice: true);

    private static ServiceDbContext CreateContext() => new(
        new DbContextOptionsBuilder<ServiceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options,
        NullDomainEventsDispatcher.Instance);

    [Fact]
    public void PackageOrderKeepsTheAgreedPriceAndNameAfterCatalogChanges()
    {
        CatalogService service = Package();
        var order = Order.Create("Ügyfél", "ugyfel@example.com", "+36301234567", "Megjegyzés", service);

        service.ChangePricing(200000m, 250000m, false);
        service.ChangeName("Új csomagnév");

        Assert.Equal(108000m, order.Price);
        Assert.Equal("Családfakutatás", order.ServiceName);
        Assert.Equal("Megjegyzés", order.Message);
        Assert.False(order.IsCustomOrder);
        Assert.Null(order.Summary);
        Assert.Matches("^[A-F0-9]{32}$", order.TrackingCode);
        Assert.IsType<OrderPlacedDomainEvent>(Assert.Single(order.DomainEvents));
    }

    [Fact]
    public void CustomOrderCanBeCreatedWithoutACatalogService()
    {
        var order = Order.CreateCustom("Ügyfél", "ugyfel@example.com", "+36301234567", "Kérés", 52500.50m, "  Levéltári kutatás  ");

        Assert.Null(order.ServiceId);
        Assert.Null(order.Service);
        Assert.True(order.IsCustomOrder);
        Assert.Equal("Egyedi árajánlat", order.ServiceName);
        Assert.Equal(52500.50m, order.Price);
        Assert.Equal("Levéltári kutatás", order.Summary);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("0.001")]
    [InlineData("1000000000000")]
    public void CustomOrderRejectsInvalidAmounts(string amount)
    {
        decimal price = decimal.Parse(amount, CultureInfo.InvariantCulture);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Order.CreateCustom("Ügyfél", "ugyfel@example.com", "+36301234567", null, price, "Kutatás"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("\n")]
    public void CustomOrderRequiresASummary(string summary) => Assert.Throws<ArgumentException>(() =>
        Order.CreateCustom("Ügyfél", "ugyfel@example.com", "+36301234567", null, 100m, summary));

    [Fact]
    public void FixedPricePackageCannotBeUsedForACustomPrice() => Assert.Throws<ArgumentException>(() =>
        Order.CreateCustom("Ügyfél", "ugyfel@example.com", "+36301234567", null, 100m, "Kutatás", Package()));

    [Fact]
    public async Task AdminPackageOrderUsesTheServerPriceEvenIfAnotherPriceIsSubmitted()
    {
        await using ServiceDbContext context = CreateContext();
        CatalogService service = Package();
        context.Services.Add(service);
        await context.SaveChangesAsync();

        var handler = new CreateAdminOrderCommandHandler(context, new CreateAdminOrderValidator());
        Result<int> result = await handler.Handle(new CreateAdminOrderCommand(
            ValidOrder with { ServiceId = service.Id, Price = 1m, Summary = "Nem egyedi ajánlat" }), default);

        Assert.True(result.IsSuccess);
        Order order = await context.Orders.SingleAsync();
        Assert.Equal(order.Id, result.Value);
        Assert.Equal(108000m, order.Price);
        Assert.Equal("Megjegyzés", order.Message);
        Assert.Null(order.Summary);
    }

    [Fact]
    public async Task AdminCustomOrderSavesTheAmountSummaryAndOptionalService()
    {
        await using ServiceDbContext context = CreateContext();
        CatalogService service = CustomService();
        context.Services.Add(service);
        await context.SaveChangesAsync();
        var handler = new CreateAdminOrderCommandHandler(context, new CreateAdminOrderValidator());

        Result<int> result = await handler.Handle(new CreateAdminOrderCommand(ValidOrder with
        {
            IsCustomOrder = true, ServiceId = service.Id, Price = 75000m, Summary = "Címerkutatás"
        }), default);

        Assert.True(result.IsSuccess);
        Order order = await context.Orders.SingleAsync();
        Assert.Equal(75000m, order.Price);
        Assert.Equal("Címerkutatás", order.Summary);
        Assert.Equal(service.Id, order.ServiceId);
    }

    [Fact]
    public async Task AdminCustomOrderWorksWithoutAnyCatalogServices()
    {
        await using ServiceDbContext context = CreateContext();
        var handler = new CreateAdminOrderCommandHandler(context, new CreateAdminOrderValidator());
        Result<int> result = await handler.Handle(new CreateAdminOrderCommand(ValidOrder with
        {
            IsCustomOrder = true, ServiceId = null, Price = 75000m, Summary = "Címerkutatás"
        }), default);

        Assert.True(result.IsSuccess);
        Assert.Null((await context.Orders.SingleAsync()).ServiceId);
    }

    [Theory]
    [InlineData(ServiceStatusCode.Inactive)]
    [InlineData(ServiceStatusCode.Archived)]
    public async Task AdminOrderRejectsUnavailableServices(ServiceStatusCode status)
    {
        await using ServiceDbContext context = CreateContext();
        CatalogService service = Package();
        service.ChangeStatus(status);
        context.Services.Add(service);
        await context.SaveChangesAsync();
        var handler = new CreateAdminOrderCommandHandler(context, new CreateAdminOrderValidator());

        Result<int> result = await handler.Handle(new CreateAdminOrderCommand(ValidOrder with { ServiceId = service.Id }), default);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Empty(context.Orders);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AdminOrderRejectsAServiceWithTheWrongPricingType(bool isCustomOrder)
    {
        await using ServiceDbContext context = CreateContext();
        CatalogService service = isCustomOrder ? Package() : CustomService();
        context.Services.Add(service);
        await context.SaveChangesAsync();
        var handler = new CreateAdminOrderCommandHandler(context, new CreateAdminOrderValidator());

        Result<int> result = await handler.Handle(new CreateAdminOrderCommand(ValidOrder with
        {
            IsCustomOrder = isCustomOrder, ServiceId = service.Id, Price = 100m, Summary = "Kutatás"
        }), default);

        Assert.True(result.IsFailure);
        Assert.Empty(context.Orders);
    }

    [Fact]
    public async Task MissingServicesReturnNotFound()
    {
        await using ServiceDbContext context = CreateContext();
        var handler = new CreateAdminOrderCommandHandler(context, new CreateAdminOrderValidator());
        Result<int> result = await handler.Handle(new CreateAdminOrderCommand(ValidOrder), default);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Empty(context.Orders);
    }

    [Fact]
    public async Task InvalidCustomOrderIsRejectedBeforeAnythingIsSaved()
    {
        await using ServiceDbContext context = CreateContext();
        var handler = new CreateAdminOrderCommandHandler(context, new CreateAdminOrderValidator());
        await Assert.ThrowsAsync<ValidationException>(() => handler.Handle(new CreateAdminOrderCommand(
            ValidOrder with { IsCustomOrder = true, ServiceId = null, Price = 0m, Summary = " " }), default));
        Assert.Empty(context.Orders);
    }

    [Fact]
    public async Task CustomOrderNotificationsUseTheStoredAmountAndSummaryWithoutAService()
    {
        var order = Order.CreateCustom("Ügyfél", "name+tag@example.com", "+36301234567", "Megjegyzés", 75000m, "Kutatás");
        var publisher = new CapturingPublisher();
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["FRONTEND_URL"] = "https://gyokereim.hu/" }).Build();

        await new OrderPlacedDomainEventHandler(publisher, configuration)
            .Handle(new OrderPlacedDomainEvent(order), default);

        Assert.NotNull(publisher.Message);
        Assert.Null(publisher.Message.ServiceId);
        Assert.Equal(75000m, publisher.Message.Price);
        Assert.Equal("Kutatás", publisher.Message.Summary);
        Assert.Contains("name%2Btag%40example.com", publisher.Message.TrackingLink, StringComparison.Ordinal);
    }

    [Fact]
    public void MigrationSnapshotMatchesTheCurrentModel()
    {
        using var context = new ServiceDbContext(new DbContextOptionsBuilder<ServiceDbContext>()
            .UseNpgsql("Host=localhost;Database=orders_model_test;Username=test;Password=test").Options, null);
        Assert.False(context.Database.HasPendingModelChanges());
    }

    private sealed class CapturingPublisher : IIntegrationEventPublisher
    {
        public OrderPlacedIntegrationEvent? Message { get; private set; }
        public Task PublishAsync<T>(T integrationEvent, CancellationToken cancellationToken = default) where T : class
        {
            Message = Assert.IsType<OrderPlacedIntegrationEvent>(integrationEvent);
            return Task.CompletedTask;
        }
    }
}
