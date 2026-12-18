
namespace Modules.Service.Messaging;

internal sealed class CreateServiceCommandHandler(
    ServiceDbContext context)
    : ICommandHandler<CreateServiceCommand>
{
    public async Task<Result> Handle(
        CreateServiceCommand command,
        CancellationToken cancellationToken)
    {
        CreateServiceDto dto = command.ServiceDto;

        var service = Domain.Service.Create(
            name: dto.Name,
            shortDescription: dto.ShortDescription,
            description: dto.Description,
            slug: dto.Slug,
            price: dto.Price,
            orderNumber: dto.OrderNumber,
            serviceStatusCode: dto.ServiceStatusCode,
            isUniquePrice: dto.IsUniquePrice,
            originalPrice: dto.OriginalPrice
        );

        context.Services.Add(service);

        await context.SaveChangesAsync(
            cancellationToken);

        return Result.Success();
    }
}
