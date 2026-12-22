using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;

namespace ModularBlazor.Module.ERP.Sales.UseCases.Orders;

public sealed record OrderInvoicedLine(string OrderNumber, int OrderLine, decimal Quantity, decimal Net);

/// <summary>This module's copy of <c>erp-finance.order-invoiced.v1</c>: a posted invoice of delivered goods of orders.</summary>
public sealed record OrderInvoiced(string CompanyCode, string InvoiceNumber, string PartyCode, IReadOnlyList<OrderInvoicedLine> Lines);

/// <summary>
/// Records what Finance invoiced against orders and publishes each order again (its invoiced quantities moved). An invoice
/// that arrives twice is recorded once. The platform saves with the inbox row, so it never saves.
/// </summary>
public sealed class OrderInvoicedHandler(IRepository<SalesOrder> orders, IIntegrationEvents events) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var invoice = envelope.DataAs<OrderInvoiced>();
        var company = invoice.CompanyCode.Trim().ToUpperInvariant();
        foreach (var group in invoice.Lines.GroupBy(l => l.OrderNumber.Trim().ToUpperInvariant()))
        {
            if (await orders.FirstOrDefaultAsync(new SalesOrderByNumberSpec(company, group.Key), ct) is not { } order) continue;
            if (order.ApplyInvoice(invoice.InvoiceNumber, [.. group.Select(l => new SalesOrder.InvoicedLine(l.OrderLine, l.Quantity))]))
                OrderEvents.Publish(events, order);
        }
    }
}
