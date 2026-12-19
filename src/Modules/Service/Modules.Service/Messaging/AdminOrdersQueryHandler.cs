namespace Modules.Service.Messaging;

internal sealed class AdminOrdersQueryHandler(
    ServiceDbContext context)
    : IQueryHandler<
        AdminOrdersQuery,
        List<AdminOrderItemDto>>
{
    public async Task<Result<List<AdminOrderItemDto>>> Handle(
        AdminOrdersQuery request,
        CancellationToken cancellationToken)
    {
        List<AdminOrderItemDto> orders =
            await context.Orders
                .AsNoTracking()
                .OrderByDescending(x => x.Created)
                .Select(x =>
                    new AdminOrderItemDto(
                        x.Id,
                        x.CustomerName,
                        x.Email,
                        x.PhoneNumber,
                        x.ServiceName,
                        x.TrackingCode,
                        x.OrderStatusCode,
                        x.Created,
                        x.Price,
                        x.IsCustomOrder))
                .ToListAsync(cancellationToken);

        return Result
            .Success<List<AdminOrderItemDto>>(
                orders);
    }
}
