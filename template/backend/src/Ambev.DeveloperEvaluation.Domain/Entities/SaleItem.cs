using Ambev.DeveloperEvaluation.Domain.Common;

namespace Ambev.DeveloperEvaluation.Domain.Entities;

public class SaleItem : BaseEntity
{
    public Guid SaleId { get; private set; }
    public Guid ProductExternalId { get; private set; }
    public string ProductName { get; private set; } = string.Empty;
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal Discount { get; private set; }
    public decimal TotalAmount { get; private set; }
    public bool Cancelled { get; private set; }

    private SaleItem() { }

    public SaleItem(Guid saleId, Guid productExternalId, string productName, int quantity, decimal unitPrice)
    {
        if (quantity > 20)
            throw new DomainException("Cannot sell more than 20 identical items in a single sale.");

        Id = Guid.NewGuid();
        SaleId = saleId;
        ProductExternalId = productExternalId;
        ProductName = productName;
        Quantity = quantity;
        UnitPrice = unitPrice;
        ApplyDiscountRules();
    }

    public void Cancel()
    {
        if (Cancelled) return;

        Cancelled = true;
        TotalAmount = 0m;
    }

    private void ApplyDiscountRules()
    {
        Discount = Quantity switch
        {
            >= 10 and <= 20 => 0.20m,
            >= 4 => 0.10m,
            _ => 0m
        };
        TotalAmount = UnitPrice * Quantity * (1 - Discount);
    }
}
