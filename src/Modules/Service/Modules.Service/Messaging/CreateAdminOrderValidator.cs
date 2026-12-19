namespace Modules.Service.Messaging;

public sealed class CreateAdminOrderValidator : AbstractValidator<CreateAdminOrderDto>
{
    public CreateAdminOrderValidator()
    {
        RuleFor(x => x.CustomerName)
            .NotEmpty().WithMessage("A megrendelő neve kötelező.")
            .MaximumLength(100);

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Az e-mail-cím kötelező.")
            .EmailAddress().WithMessage("Érvényes e-mail-címet adj meg.")
            .MaximumLength(255);

        RuleFor(x => x.PhoneNumber)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("A telefonszám kötelező.")
            .MaximumLength(30)
            .Matches(@"^\+?[\s()-]*(?:[0-9][\s()-]*){7,15}$")
            .WithMessage("Érvényes telefonszámot adj meg.");

        RuleFor(x => x.ServiceId)
            .GreaterThan(0)
            .When(x => x.ServiceId.HasValue);

        RuleFor(x => x.ServiceId)
            .NotNull().WithMessage("Válassz csomagot.")
            .When(x => !x.IsCustomOrder);

        RuleFor(x => x.Price)
            .NotNull().WithMessage("Az egyedi ajánlat összege kötelező.")
            .When(x => x.IsCustomOrder);

        When(x => x.IsCustomOrder && x.Price.HasValue, () =>
            RuleFor(x => x.Price!.Value)
                .GreaterThan(0).WithMessage("Az összegnek pozitívnak kell lennie.")
                .LessThanOrEqualTo(999_999_999_999.99m)
                .PrecisionScale(18, 2, true)
                .WithMessage("Az összeg legfeljebb két tizedesjegyet tartalmazhat."));

        RuleFor(x => x.Summary)
            .NotEmpty().WithMessage("Az egyedi ajánlat összefoglalója kötelező.")
            .When(x => x.IsCustomOrder);

        RuleFor(x => x.Summary).MaximumLength(4000);
        RuleFor(x => x.Message).MaximumLength(4000);
    }
}
