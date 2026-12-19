namespace Modules.Service.Messaging;

internal sealed record CreateAdminOrderCommand(CreateAdminOrderDto Order) : ICommand<int>;
