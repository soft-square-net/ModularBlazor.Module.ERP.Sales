using Ardalis.Result;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;
using ModularBlazor.Module.ERP.Sales.UseCases;
using ModularBlazor.Module.ERP.Sales.UseCases.Orders;
using ModularBlazor.Module.ERP.Sales.UseCases.Pricing;

namespace ModularBlazor.Module.ERP.Sales.IntegrationTests.Data;

/// <summary>What Finance invoiced against an order, and the customer's credit limit when an order is approved.</summary>
public sealed partial class OrderFlowTests
{
    private static IntegrationEnvelope InvoiceEnvelope(OrderInvoiced invoice) =>
        new(Guid.NewGuid(), SalesEvents.OrderInvoiced, "acme", "doc", DateTimeOffset.UnixEpoch, "test", "erp-finance",
            System.Text.Json.JsonSerializer.SerializeToElement(invoice, IntegrationEnvelope.JsonOptions));

    private async Task<(OrderDto Order, List<(string Type, object Data)> Published)> InvoicedAsync(string tenant, OrderDto order, string invoice, params OrderInvoicedLine[] lines)
    {
        await using var context = database.For(tenant);
        var events = new NoEvents();
        await new OrderInvoicedHandler(new EfRepository<SalesOrder>(context), events).HandleAsync(InvoiceEnvelope(new OrderInvoiced("HQ", invoice, "CUS1", lines)), Ct);
        await context.SaveChangesAsync(Ct);
        return (await GetAsync(tenant, order.Id), events.Published);
    }

    [Fact]
    public async Task AnInvoiceShowsOnTheLinesPublishesTheOrderAgainAndCountsOnce()
    {
        var order = await ApprovedAsync("i-part", new SalesLineInput(null, "PEN", null, 10, 5m), new SalesLineInput(null, "INK", null, 4, 2m));

        var (after, published) = await InvoicedAsync("i-part", order, "INV-1", new OrderInvoicedLine(order.Number!, 1, 6m, 30m));

        (after.Status, after.Version).ShouldBe((OrderStatus.Approved, order.Version + 1));
        after.Lines.Select(l => (l.LineNumber, l.InvoicedQuantity)).ShouldBe([(1, 6m), (2, 0m)]);
        published.Select(p => p.Data).OfType<OrderChanged>().Single().Lines.Select(l => l.InvoicedQuantity).ShouldBe([6m, 0m]);

        var (again, republished) = await InvoicedAsync("i-part", order, "INV-1", new OrderInvoicedLine(order.Number!, 1, 6m, 30m));
        again.Lines[0].InvoicedQuantity.ShouldBe(6m);
        republished.ShouldBeEmpty();
    }

    [Fact]
    public async Task AnInvoiceForAnUnknownOrderOrLineIsIgnored()
    {
        var order = await ApprovedAsync("i-none");

        var (after, published) = await InvoicedAsync("i-none", order, "INV-1", new OrderInvoicedLine("SO-2099-000009", 1, 1m, 1m), new OrderInvoicedLine(order.Number!, 9, 1m, 1m));

        after.Version.ShouldBe(order.Version);
        published.ShouldBeEmpty();
    }

    private async Task<OrderDto> SubmittedAsync(string tenant, string customer, params SalesLineInput[] lines)
    {
        var order = await OkAsync(tenant, await DraftAsync(tenant, Body(customer, lines)), "submit");
        return order;
    }

    [Fact]
    public async Task AnOrderWithinTheCustomersCreditLimitIsApproved()
    {
        await SeedAsync("c-ok");
        var order = await SubmittedAsync("c-ok", "LIM1", new SalesLineInput(null, "PEN", null, 10, 60m)); // 600
        var finance = new FakeReceivables(400m); // 400 + 600 = 1000, the limit

        var approved = await StepAsync("c-ok", order, "approve", "sara", receivables: finance);

        approved.IsSuccess.ShouldBeTrue(string.Join("; ", approved.Errors));
        approved.Value.Status.ShouldBe(OrderStatus.Approved);
    }

    [Fact]
    public async Task AnOrderThatTakesTheCustomerOverTheirLimitIsRefusedAndStaysSubmitted()
    {
        await SeedAsync("c-over");
        var order = await SubmittedAsync("c-over", "LIM1", new SalesLineInput(null, "PEN", null, 10, 60m));

        var refused = await StepAsync("c-over", order, "approve", "sara", receivables: new FakeReceivables(400.01m));

        refused.Status.ShouldBe(ResultStatus.Conflict);
        string.Join(' ', refused.Errors).ShouldContain("credit limit of 1000");
        (await GetAsync("c-over", order.Id)).Status.ShouldBe(OrderStatus.Submitted);
    }

    [Fact]
    public async Task OtherApprovedOrdersCountUntilTheyAreInvoicedAndPaid()
    {
        await SeedAsync("c-others");
        var first = await SubmittedAsync("c-others", "LIM1", new SalesLineInput(null, "PEN", null, 10, 60m)); // 600
        (await StepAsync("c-others", first, "approve", "sara", receivables: new FakeReceivables(0m))).IsSuccess.ShouldBeTrue();
        var second = await SubmittedAsync("c-others", "LIM1", new SalesLineInput(null, "PEN", null, 10, 60m)); // another 600

        var tooMuch = await StepAsync("c-others", second, "approve", "sara", receivables: new FakeReceivables(0m));
        tooMuch.Status.ShouldBe(ResultStatus.Conflict);
        string.Join(' ', tooMuch.Errors).ShouldContain("600 on other approved orders");

        // The first order is delivered, invoiced and paid: Finance shows nothing open, and the order adds nothing.
        var firstNow = await GetAsync("c-others", first.Id);
        var (delivered, _) = await DeliveredAsync("c-others", firstNow, "ISS-1", null, new OrderDeliveryLine(1, "PEN", 10m, 3m));
        await InvoicedAsync("c-others", delivered, "INV-1", new OrderInvoicedLine(delivered.Number!, 1, 10m, 600m));
        (await StepAsync("c-others", second, "approve", "sara", receivables: new FakeReceivables(0m))).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task ACustomerWithoutALimitIsNotCheckedAndFinanceIsNotAsked()
    {
        await SeedAsync("c-none");
        var order = await SubmittedAsync("c-none", "CUS1", new SalesLineInput(null, "PEN", null, 10, 5000m));
        var finance = new FakeReceivables(1_000_000m);

        var approved = await StepAsync("c-none", order, "approve", "sara", receivables: finance);

        approved.IsSuccess.ShouldBeTrue(string.Join("; ", approved.Errors));
        finance.Asked.ShouldBe(0);
    }

    [Fact]
    public async Task WhenFinanceCannotBeAskedALimitedCustomersOrderIsNotApproved()
    {
        await SeedAsync("c-down");
        var order = await SubmittedAsync("c-down", "LIM1", new SalesLineInput(null, "PEN", null, 1, 5m));

        var result = await StepAsync("c-down", order, "approve", "sara", receivables: new FakeReceivables(0m, down: true));

        result.Status.ShouldBe(ResultStatus.Unavailable);
        string.Join(' ', result.Errors).ShouldContain("cannot be checked");
        (await GetAsync("c-down", order.Id)).Status.ShouldBe(OrderStatus.Submitted);
    }
}
