namespace Modules.Service.Application.DomainEventHandlers;

internal sealed class OrderPlacedDomainEventHandler
    : INotificationHandler<OrderPlacedDomainEvent>
{
    private readonly IIntegrationEventPublisher _publisher;
    private readonly IConfiguration _configuration;

    public OrderPlacedDomainEventHandler(
        IIntegrationEventPublisher publisher, IConfiguration configuration)
    {
        _publisher = publisher;
        _configuration = configuration;
    }

    public async Task Handle(
        OrderPlacedDomainEvent notification,
        CancellationToken cancellationToken)
    {
        Domain.Order order = notification.Order;
        string frontendUrl = (_configuration["FRONTEND_URL"]
            ?? throw new InvalidOperationException("A FRONTEND_URL nincs beállítva.")).TrimEnd('/');
        var integrationEvent = new OrderPlacedIntegrationEvent(
            order.Id,
            order.CustomerName,
            order.Email,
            order.PhoneNumber,
            order.Message,
            order.ServiceName,
            order.Price,
            $"{frontendUrl}/nyomkovetes/{order.TrackingCode}/{Uri.EscapeDataString(order.Email)}",
            order.ServiceId,
            order.Summary);

        await _publisher.PublishAsync(
            integrationEvent,
            cancellationToken);
    }
}


