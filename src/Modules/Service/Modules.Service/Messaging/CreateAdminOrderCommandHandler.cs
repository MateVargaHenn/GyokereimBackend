namespace Modules.Service.Messaging;

internal sealed class CreateAdminOrderCommandHandler(
    ServiceDbContext context,
    IValidator<CreateAdminOrderDto> validator)
    : ICommandHandler<CreateAdminOrderCommand, int>
{
    public async Task<Result<int>> Handle(
        CreateAdminOrderCommand request,
        CancellationToken cancellationToken)
    {
        CreateAdminOrderDto dto = request.Order;
        await validator.ValidateAndThrowAsync(dto, cancellationToken);

        Domain.Service? service = null;

        if (dto.ServiceId.HasValue)
        {
            service = await context.Services.SingleOrDefaultAsync(
                x => x.Id == dto.ServiceId.Value,
                cancellationToken);

            if (service is null)
            {
                return Result.Failure<int>(new Error(
                    "Order.ServiceNotFound", ErrorType.NotFound, "A szolgáltatás nem található."));
            }

            if (service.ServiceStatusCode != ServiceStatusCode.Active ||
                service.IsUniquePrice != dto.IsCustomOrder)
            {
                return Result.Failure<int>(new Error(
                    "Order.ServiceChanged", ErrorType.Validation,
                    "A kiválasztott szolgáltatás nem elérhető ehhez a rendeléstípushoz. Frissítsd a szolgáltatáslistát."));
            }
        }

        string? message = string.IsNullOrWhiteSpace(dto.Message) ? null : dto.Message.Trim();

        Domain.Order order = dto.IsCustomOrder
            ? Domain.Order.CreateCustom(
                dto.CustomerName.Trim(), dto.Email.Trim(), dto.PhoneNumber.Trim(), message,
                dto.Price!.Value, dto.Summary!, service)
            : Domain.Order.Create(
                dto.CustomerName.Trim(), dto.Email.Trim(), dto.PhoneNumber.Trim(), message, service!);

        await context.Orders.AddAsync(order, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        return Result.Success(order.Id);
    }
}
