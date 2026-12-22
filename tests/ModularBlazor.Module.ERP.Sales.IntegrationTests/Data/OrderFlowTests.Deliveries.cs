using Ardalis.Result;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.SharedKernel;
using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;
using ModularBlazor.Module.ERP.Sales.UseCases;
using ModularBlazor.Module.ERP.Sales.UseCases.Orders;
using ModularBlazor.Module.ERP.Sales.UseCases.Pricing;

namespace ModularBlazor.Module.ERP.Sales.IntegrationTests.Data;

/// <summary>What Inventory delivered against an order: the order follows, closes itself when everything is out, and takes a reversal back.</summary>
public sealed partial class OrderFlowTests
{
    private static IntegrationEnvelope DeliveryEnvelope(OrderDelivered delivery) =>
        new(Guid.NewGuid(), SalesEvents.OrderDelivery, "acme", "doc", DateTimeOffset.UnixEpoch, "test", "erp-inventory",
            System.Text.Json.JsonSerializer.SerializeToElement(delivery, IntegrationEnvelope.JsonOptions));

    private async Task<OrderDto> ApprovedAsync(string tenant, params SalesLineInput[] lines)
    {
        await SeedAsync(tenant);
        var order = await OkAsync(tenant, await DraftAsync(tenant, Body("CUS1", lines)), "submit");
        return await OkAsync(tenant, order, "approve", "sara");
    }

    private async Task<(OrderDto Order, List<(string Type, object Data)> Published)> DeliveredAsync(string tenant, OrderDto order, string document, string? reverses, params OrderDeliveryLine[] lines)
    {
        await using var context = database.For(tenant);
        var events = new NoEvents();
        await new OrderDeliveryHandler(new EfRepository<SalesOrder>(context), events).HandleAsync(DeliveryEnvelope(new OrderDelivered("HQ", order.Number!, document, reverses, lines)), Ct);
        await context.SaveChangesAsync(Ct);
        var read = await new Orders(context, "mona").Get.Handle(new GetOrderQuery("HQ", order.Id), Ct);
        return (read.Value, events.Published);
    }

    [Fact]
    public async Task APartialDeliveryShowsOnTheLinesAndPublishesTheOrderAgain()
    {
        var order = await ApprovedAsync("d-part", new SalesLineInput(null, "PEN", null, 10, 5m), new SalesLineInput(null, "INK", null, 4, 2m));

        var (after, published) = await DeliveredAsync("d-part", order, "ISS-1", null, new OrderDeliveryLine(1, "PEN", 6m, 3m));

        (after.Status, after.Version).ShouldBe((OrderStatus.Approved, order.Version + 1));
        after.Lines.Select(l => (l.LineNumber, l.DeliveredQuantity)).ShouldBe([(1, 6m), (2, 0m)]);
        var changed = published.Select(p => p.Data).OfType<OrderChanged>().Single();
        (changed.Status, changed.Version).ShouldBe(("Approved", after.Version));
        changed.Lines.Select(l => l.DeliveredQuantity).ShouldBe([6m, 0m]);
    }

    [Fact]
    public async Task DeliveringTheLastOfAnOrderClosesItAndAReversalReopensIt()
    {
        var order = await ApprovedAsync("d-close");

        var (closed, _) = await DeliveredAsync("d-close", order, "ISS-1", null, new OrderDeliveryLine(1, "PEN", 10m, 3m));
        closed.Status.ShouldBe(OrderStatus.Closed);

        var (reopened, published) = await DeliveredAsync("d-close", closed, "REV-1", "ISS-1", new OrderDeliveryLine(1, "PEN", -4m, 3m));
        (reopened.Status, reopened.Lines[0].DeliveredQuantity).ShouldBe((OrderStatus.Approved, 6m));
        published.Select(p => p.Data).OfType<OrderChanged>().Single().Status.ShouldBe("Approved");
    }

    [Fact]
    public async Task AnOrderClosedByHandStaysClosedWhenADeliveryIsReversed()
    {
        var order = await ApprovedAsync("d-hand");
        var (partly, _) = await DeliveredAsync("d-hand", order, "ISS-1", null, new OrderDeliveryLine(1, "PEN", 4m, 3m));
        await using (var context = database.For("d-hand"))
            (await new CloseOrderHandler(new EfRepository<SalesOrder>(context), new NoEvents()).Handle(new CloseOrderCommand("HQ", partly.Id, partly.Version), Ct)).IsSuccess.ShouldBeTrue();
        var closed = (await GetAsync("d-hand", partly.Id));

        var (after, _) = await DeliveredAsync("d-hand", closed, "REV-1", "ISS-1", new OrderDeliveryLine(1, "PEN", -4m, 3m));

        (after.Status, after.Lines[0].DeliveredQuantity).ShouldBe((OrderStatus.Closed, 0m));
    }

    [Fact]
    public async Task TheSameDeliveryDocumentCountsOnceAndAnUnknownOrderIsIgnored()
    {
        var order = await ApprovedAsync("d-twice");
        await DeliveredAsync("d-twice", order, "ISS-1", null, new OrderDeliveryLine(1, "PEN", 4m, 3m));

        var (again, published) = await DeliveredAsync("d-twice", order, "ISS-1", null, new OrderDeliveryLine(1, "PEN", 4m, 3m));

        again.Lines[0].DeliveredQuantity.ShouldBe(4m);
        published.ShouldBeEmpty();
        await using var context = database.For("d-twice");
        await new OrderDeliveryHandler(new EfRepository<SalesOrder>(context), new NoEvents()).HandleAsync(
            DeliveryEnvelope(new OrderDelivered("HQ", "SO-2099-000009", "ISS-9", null, [new OrderDeliveryLine(1, "PEN", 1m, 1m)])), Ct);
    }

    [Fact]
    public async Task AnOrderWithGoodsOutCannotBeCancelledOrHaveItsLineRemovedOrItsQuantityCutBelowWhatWentOut()
    {
        var order = await ApprovedAsync("d-guard", new SalesLineInput(null, "PEN", null, 10, 5m), new SalesLineInput(null, "INK", null, 4, 2m));
        var (delivered, _) = await DeliveredAsync("d-guard", order, "ISS-1", null, new OrderDeliveryLine(1, "PEN", 6m, 3m));

        (await Should.ThrowAsync<DomainException>(() => StepAsync("d-guard", delivered, "cancel"))).Message.ShouldContain("cannot be cancelled");

        var revised = await OkAsync("d-guard", delivered, "revise");
        await using var context = database.For("d-guard");
        var orders = new Orders(context, "mona");
        var cut = await Should.ThrowAsync<DomainException>(async () => await orders.Update.Handle(new UpdateOrderCommand("HQ", revised.Id, revised.Version,
            Body("CUS1", new SalesLineInput(1, "PEN", null, 5, 5m), new SalesLineInput(2, "INK", null, 4, 2m))), Ct));
        cut.Message.ShouldContain("6 are delivered");
        var dropped = await Should.ThrowAsync<DomainException>(async () => await orders.Update.Handle(new UpdateOrderCommand("HQ", revised.Id, revised.Version,
            Body("CUS1", new SalesLineInput(2, "INK", null, 4, 2m))), Ct));
        dropped.Message.ShouldContain("has goods delivered");
    }

    [Fact]
    public async Task WhileRevisedADeliveryAgainstTheApprovedLinesStillCountsAndRaisesACutQuantity()
    {
        var order = await ApprovedAsync("d-rev", new SalesLineInput(null, "PEN", null, 10, 5m));
        var revised = await OkAsync("d-rev", order, "revise");
        await using (var context = database.For("d-rev"))
        {
            var cutTo = await new Orders(context, "mona").Update.Handle(new UpdateOrderCommand("HQ", revised.Id, revised.Version, Body("CUS1", new SalesLineInput(1, "PEN", null, 3, 5m))), Ct);
            cutTo.IsSuccess.ShouldBeTrue(string.Join("; ", cutTo.Errors));
            revised = cutTo.Value;
        }

        var (after, _) = await DeliveredAsync("d-rev", revised, "ISS-1", null, new OrderDeliveryLine(1, "PEN", 5m, 3m));

        (after.Status, after.Lines[0].Quantity, after.Lines[0].DeliveredQuantity).ShouldBe((OrderStatus.Draft, 5m, 5m));
    }

    private async Task<OrderDto> GetAsync(string tenant, int id)
    {
        await using var context = database.For(tenant);
        return (await new Orders(context, "mona").Get.Handle(new GetOrderQuery("HQ", id), Ct)).Value;
    }
}
