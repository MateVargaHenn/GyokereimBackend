namespace Modules.Service.Domain;

internal sealed class Order : Entity
{
    internal string CustomerName { get; private set; } = string.Empty;
    internal string Email { get; private set; } = string.Empty;
    internal string PhoneNumber { get; private set; } = string.Empty;
    internal string? Message { get; private set; }
    internal OrderStatusCode OrderStatusCode { get; private set; }
    internal OrderStatus OrderStatus { get; private set; } = default!;
    internal int? ServiceId { get; private set; }
    internal Domain.Service? Service { get; private set; }
    internal string ServiceName { get; private set; } = string.Empty;
    internal decimal Price { get; private set; }
    internal bool IsCustomOrder { get; private set; }
    internal string? Summary { get; private set; }
    internal string TrackingCode { get; private set; } = string.Empty; 
    internal DateTime Created { get; private set; }

    public static Order Create(
        string customerName,
        string email,
        string phoneNumber,
        string? message,
        Domain.Service service)
    {
        ArgumentNullException.ThrowIfNull(service);

        Order order = CreateCustomerOrder(customerName, email, phoneNumber, message);
        order.ServiceId = service.Id;
        order.Service = service;
        order.ServiceName = service.Name;
        order.Price = service.Price;
        order.IsCustomOrder = service.IsUniquePrice;

        order.RaiseDomainEvent(new OrderPlacedDomainEvent(order));

        return order;
    }

    public static Order CreateCustom(
        string customerName,
        string email,
        string phoneNumber,
        string? message,
        decimal price,
        string summary,
        Domain.Service? service = null)
    {
        if (price <= 0 || price > 999_999_999_999.99m || decimal.Round(price, 2) != price)
        {
            throw new ArgumentOutOfRangeException(nameof(price), "Érvénytelen ajánlati összeg.");
        }

        if (string.IsNullOrWhiteSpace(summary))
        {
            throw new ArgumentException("Az egyedi ajánlat összefoglalója kötelező.", nameof(summary));
        }

        if (service is not null && !service.IsUniquePrice)
        {
            throw new ArgumentException("Csomag ára nem írható felül egyedi összeggel.", nameof(service));
        }

        Order order = CreateCustomerOrder(customerName, email, phoneNumber, message);
        order.ServiceId = service?.Id;
        order.Service = service;
        order.ServiceName = service?.Name ?? "Egyedi árajánlat";
        order.Price = price;
        order.IsCustomOrder = true;
        order.Summary = summary.Trim();

        order.RaiseDomainEvent(new OrderPlacedDomainEvent(order));

        return order;
    }

    private static Order CreateCustomerOrder(
        string customerName,
        string email,
        string phoneNumber,
        string? message) => new()
        {
            CustomerName = customerName,
            Email = email,
            PhoneNumber = phoneNumber,
            Message = message,
            TrackingCode = GenerateTrackingCode(),

            OrderStatusCode = OrderStatusCode.Created,
            Created = DateTime.UtcNow
        };

    private static string GenerateTrackingCode() => Guid.NewGuid()
            .ToString("N")
            .ToUpperInvariant();

    public void ChangeStatus(OrderStatusCode newStatus)
    {
        if (OrderStatusCode == newStatus)
        {
            return;
        }
        OrderStatusCode = newStatus;
        RaiseDomainEvent(
            new OrderStatusChangedDomainEvent(this));
    }
}
