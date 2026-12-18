namespace Modules.Service.Messaging;

internal sealed record AdminServicesQuery
    : IQuery<List<AdminServiceDto>>;
