namespace ModularSlices.Modules.Catalog.Features.CreateProduct;

internal sealed class CreateProductRequestValidator : AbstractValidator<CreateProductRequest>
{
    public CreateProductRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(200);
        RuleFor(r => r.Price).GreaterThan(0);
        RuleFor(r => r.Stock).GreaterThanOrEqualTo(0);
    }
}
