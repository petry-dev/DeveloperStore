using FluentValidation;

namespace Ambev.DeveloperEvaluation.WebApi.Features.Sales.CreateSale;

public class CreateSaleRequestValidator : AbstractValidator<CreateSaleRequest>
{
    public CreateSaleRequestValidator()
    {
        RuleFor(r => r.SaleNumber).NotEmpty().MaximumLength(50);
        RuleFor(r => r.SaleDate).NotEmpty();
        RuleFor(r => r.CustomerExternalId).NotEqual(Guid.Empty);
        RuleFor(r => r.CustomerName).NotEmpty().MaximumLength(150);
        RuleFor(r => r.BranchExternalId).NotEqual(Guid.Empty);
        RuleFor(r => r.BranchName).NotEmpty().MaximumLength(150);
        RuleFor(r => r.Items).NotEmpty();
        RuleForEach(r => r.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.ProductExternalId).NotEqual(Guid.Empty);
            item.RuleFor(i => i.ProductName).NotEmpty().MaximumLength(150);
            item.RuleFor(i => i.Quantity).GreaterThan(0);
            item.RuleFor(i => i.UnitPrice).GreaterThan(0);
        });
    }
}
