using Ambev.DeveloperEvaluation.Domain.Common;
using Ambev.DeveloperEvaluation.Domain.Events;

namespace Ambev.DeveloperEvaluation.Domain.Entities;

public class Sale : BaseEntity
{
    public string SaleNumber { get; private set; } = string.Empty;
    public DateTime SaleDate { get; private set; }
    public Guid CustomerExternalId { get; private set; }
    public string CustomerName { get; private set; } = string.Empty;
    public Guid BranchExternalId { get; private set; }
    public string BranchName { get; private set; } = string.Empty;
    public decimal TotalAmount { get; private set; }
    public bool Cancelled { get; private set; }

    private readonly List<SaleItem> _items = [];
    public IReadOnlyCollection<SaleItem> Items => _items.AsReadOnly();

    private Sale() { }

    public static Sale Create(
        string saleNumber,
        DateTime saleDate,
        Guid customerExternalId,
        string customerName,
        Guid branchExternalId,
        string branchName,
        IEnumerable<(Guid ProductExternalId, string ProductName, int Quantity, decimal UnitPrice)> items)
    {
        var sale = new Sale
        {
            Id = Guid.NewGuid(),
            SaleNumber = saleNumber,
            SaleDate = saleDate,
            CustomerExternalId = customerExternalId,
            CustomerName = customerName,
            BranchExternalId = branchExternalId,
            BranchName = branchName
        };

        foreach (var item in items)
            sale._items.Add(new SaleItem(sale.Id, item.ProductExternalId, item.ProductName, item.Quantity, item.UnitPrice));

        sale.RecalculateTotal();
        sale.RaiseDomainEvent(new SaleCreatedEvent(sale.Id, sale.SaleNumber));
        return sale;
    }

    public void Update(
        DateTime saleDate,
        Guid customerExternalId,
        string customerName,
        Guid branchExternalId,
        string branchName,
        IEnumerable<(Guid ProductExternalId, string ProductName, int Quantity, decimal UnitPrice)> items)
    {
        SaleDate = saleDate;
        CustomerExternalId = customerExternalId;
        CustomerName = customerName;
        BranchExternalId = branchExternalId;
        BranchName = branchName;

        _items.Clear();
        foreach (var item in items)
            _items.Add(new SaleItem(Id, item.ProductExternalId, item.ProductName, item.Quantity, item.UnitPrice));

        RecalculateTotal();
        RaiseDomainEvent(new SaleModifiedEvent(Id, SaleNumber));
    }

    public void Cancel()
    {
        if (Cancelled)
            throw new DomainException($"Sale {SaleNumber} is already cancelled.");

        Cancelled = true;
        RaiseDomainEvent(new SaleCancelledEvent(Id, SaleNumber));
    }

    public void CancelItem(Guid itemId)
    {
        var item = _items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new KeyNotFoundException($"Item {itemId} not found in sale {SaleNumber}.");

        item.Cancel();
        RecalculateTotal();
        RaiseDomainEvent(new ItemCancelledEvent(Id, SaleNumber, itemId));
    }

    private void RecalculateTotal()
    {
        TotalAmount = _items.Where(i => !i.Cancelled).Sum(i => i.TotalAmount);
    }
}
