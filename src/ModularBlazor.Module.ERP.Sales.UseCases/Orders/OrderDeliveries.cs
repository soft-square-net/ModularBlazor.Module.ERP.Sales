using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;

namespace ModularBlazor.Module.ERP.Sales.UseCases.Orders;

public sealed record OrderDeliveryLine(int OrderLine, string ItemCode, decimal Quantity, decimal UnitCost);

/// <summary>This module's copy of <c>erp-inventory.order-delivery.v1</c>: goods delivered against a sales order, or (negative quantities) a delivery reversed.</summary>
public sealed record OrderDelivered(string CompanyCode, string OrderNumber, string DocumentNumber, string? Reverses, IReadOnlyList<OrderDeliveryLine> Lines);

/// <summary>
/// Records what Inventory delivered against an order and publishes the order again (its status and delivered quantities
/// moved). A document that arrives twice is recorded once. The platform saves with the inbox row, so it never saves.
/// </summary>
public sealed class OrderDeliveryHandler(IRepository<SalesOrder> orders, IIntegrationEvents events) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var delivery = envelope.DataAs<OrderDelivered>();
        if (await orders.FirstOrDefaultAsync(new SalesOrderByNumberSpec(delivery.CompanyCode.Trim().ToUpperInvariant(), delivery.OrderNumber), ct) is not { } order) return;
        if (order.ApplyDelivery(delivery.DocumentNumber, [.. delivery.Lines.Select(l => new SalesOrder.DeliveredLine(l.OrderLine, l.ItemCode, l.Quantity))]))
            OrderEvents.Publish(events, order);
    }
}
