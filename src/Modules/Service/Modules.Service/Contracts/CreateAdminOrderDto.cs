namespace Modules.Service.Contracts;

public sealed record CreateAdminOrderDto(
    string CustomerName,
    string Email,
    string PhoneNumber,
    bool IsCustomOrder,
    int? ServiceId,
    decimal? Price,
    string? Summary,
    string? Message);
