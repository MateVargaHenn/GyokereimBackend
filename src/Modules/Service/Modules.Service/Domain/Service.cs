using Modules.Service.Exceptions;

namespace Modules.Service.Domain;

internal sealed class Service : Entity
{
    internal string Name { get; private set; } = null!;
    internal string ShortDescription { get; private set; } = null!;
    internal string Description { get; private set; } = null!;
    internal string Slug { get; private set; } = null!;
    internal decimal? OriginalPrice { get; private set; } = 0.0m;
    internal decimal Price { get; private set; } = 0.0m;
    internal bool IsUniquePrice { get; private set; }
    internal int OrderNumber { get; private set; } = 0;
    internal ServiceStatusCode ServiceStatusCode { get; private set; } = ServiceStatusCode.Inactive;
    private readonly List<Order> _orders = [];

    internal IReadOnlyCollection<Order> Orders =>
        _orders;

    public static Service Create(
    string name,
    string shortDescription,
    string description,
    string slug,
    decimal price,
    int orderNumber,
    ServiceStatusCode serviceStatusCode,
    bool isUniquePrice = false,
    decimal? originalPrice = null)
    {
        Service service = new();

        service.ChangeName(name);
        service.ChangeShortDescription(shortDescription);
        service.ChangeDescription(description);
        service.ChangeSlug(slug);
        service.ChangeStatus(serviceStatusCode);
        service.ChangeOrderNumber(orderNumber);

        service.ChangePricing(
            price,
            originalPrice ?? price,
            isUniquePrice
        );

        return service;
    }

    public void ChangePricing(
    decimal price,
    decimal? originalPrice,
    bool isUniquePrice)
    {
        if (isUniquePrice)
        {
            IsUniquePrice = true;
            OriginalPrice = null;
            Price = 0m;

            return;
        }

        if (price <= 0)
        {
            throw new InvalidServicePriceException();
        }

        if (originalPrice.HasValue && originalPrice.Value <= 0)
        {
            throw new InvalidServicePriceException();
        }

        IsUniquePrice = false;
        OriginalPrice = originalPrice;
        Price = price;
    }

    public void ChangeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidServiceNameException();
        }

        Name = name;
    }

    public void ChangeShortDescription(
        string shortDescription)
    {
        if (string.IsNullOrWhiteSpace(shortDescription))
        {
            throw new InvalidServiceShortDescriptionException();
        }

        ShortDescription = shortDescription;
    }

    public void ChangeDescription(
        string description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            throw new InvalidServiceDescriptionException();
        }

        Description = description;
    }

    public void ChangeSlug(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            throw new InvalidServiceSlugException();
        }

        Slug = slug;
    }

    public void ChangePrice(decimal price) => ChangePricing(
            price,
            OriginalPrice ?? Price,
            IsUniquePrice
        );

    public void ChangeStatus(
        ServiceStatusCode serviceStatusCode)
    {
        if (!System.Enum.IsDefined(serviceStatusCode))
        {
            throw new InvalidServiceStatusCodeException();
        }

        ServiceStatusCode = serviceStatusCode;
    }

    internal void ChangeOrderNumber(int orderNumber) => OrderNumber = orderNumber;
}
