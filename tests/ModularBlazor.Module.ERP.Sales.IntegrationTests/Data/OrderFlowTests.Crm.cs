using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;
using ModularBlazor.Module.ERP.Sales.Core.QuotationAggregate;
using ModularBlazor.Module.ERP.Sales.UseCases;
using ModularBlazor.Module.ERP.Sales.UseCases.Orders;
using ModularBlazor.Module.ERP.Sales.UseCases.Quotations;

namespace ModularBlazor.Module.ERP.Sales.IntegrationTests.Data;

/// <summary>Quotations CRM asks for: made once, answered, and the deal reported won when the order is approved.</summary>
public sealed partial class OrderFlowTests
{
    private static IntegrationEnvelope CrmEnvelope(QuotationRequested request) =>
        new(Guid.NewGuid(), SalesEvents.QuotationRequested, "acme", "crm", DateTimeOffset.UnixEpoch, "test", "erp-crm",
            System.Text.Json.JsonSerializer.SerializeToElement(request, IntegrationEnvelope.JsonOptions));

    private static QuotationRequested Request(Guid key, string customer = "CUS1", string item = "PEN", DateOnly? validUntil = null) =>
        new(key, "hq", "O-000007", "Printing press", customer, item, 2m, 250m, validUntil ?? DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30), "mona");

    private async Task<List<(string Type, object Data)>> AskAsync(string tenant, QuotationRequested request)
    {
        await using var context = database.For(tenant);
        var orders = new Orders(context, "mona");
        await orders.CrmRequest.HandleAsync(CrmEnvelope(request), Ct);
        await context.SaveChangesAsync(Ct);
        return orders.Events.Published;
    }

    private async Task<List<Quotation>> QuotationsAsync(string tenant)
    {
        await using var context = database.For(tenant);
        return await context.Quotations.Include(q => q.Lines).ToListAsync(Ct);
    }

    [Fact]
    public async Task ARequestMakesADraftQuotationAtTheAgreedPriceAndIsAnsweredOnce()
    {
        await SeedAsync("c-make");
        var key = Guid.NewGuid();

        var published = await AskAsync("c-make", Request(key));

        var made = (await QuotationsAsync("c-make")).Single();
        (made.Status, made.CustomerCode, made.Currency, made.Reference, made.Total).ShouldBe((QuotationStatus.Draft, "CUS1", "EGP", $"CRM:{key:N}", 500m));
        made.Notes.ShouldBe("From the CRM opportunity O-000007: Printing press");
        made.Lines.Select(l => (l.ItemCode, l.Quantity, l.UnitPrice)).ShouldBe([("PEN", 2m, 250m)]);
        var answer = published.Single(e => e.Type == SalesEvents.QuotationAnswered);
        ((QuotationAnswered)answer.Data).ShouldBe(new QuotationAnswered(key, "HQ", true, null));
    }

    [Fact]
    public async Task AskingTwiceMakesOneQuotationAndAnswersBothTimes()
    {
        await SeedAsync("c-twice");
        var key = Guid.NewGuid();

        await AskAsync("c-twice", Request(key));
        var again = await AskAsync("c-twice", Request(key));

        (await QuotationsAsync("c-twice")).Count.ShouldBe(1);
        ((QuotationAnswered)again.Single().Data).Accepted.ShouldBeTrue();
    }

    [Theory]
    [InlineData("NOBODY", "PEN", "There is no customer")]
    [InlineData("SUP1", "PEN", "not a customer")]
    [InlineData("CUS1", "NOPE", "There is no item")]
    [InlineData("CUS1", "OLD", "is not active")]
    public async Task ARequestForSomethingUnusableIsAnsweredWithTheReasonAndMakesNothing(string customer, string item, string reason)
    {
        var tenant = $"c-bad-{customer}-{item}".ToLowerInvariant();
        await SeedAsync(tenant);
        var key = Guid.NewGuid();

        var published = await AskAsync(tenant, Request(key, customer, item));

        (await QuotationsAsync(tenant)).ShouldBeEmpty();
        var answer = (QuotationAnswered)published.Single().Data;
        (answer.Key, answer.Accepted).ShouldBe((key, false));
        answer.Reason.ShouldNotBeNull().ShouldContain(reason);
    }

    [Fact]
    public async Task APastValidityDateIsAnsweredWithTheReasonToo()
    {
        await SeedAsync("c-late");

        var published = await AskAsync("c-late", Request(Guid.NewGuid(), validUntil: new DateOnly(2020, 1, 1)));

        (await QuotationsAsync("c-late")).ShouldBeEmpty();
        ((QuotationAnswered)published.Single().Data).Accepted.ShouldBeFalse();
    }

    [Fact]
    public async Task AnUnknownCompanyIsAnsweredWithAReason()
    {
        await SeedAsync("c-co");

        var published = await AskAsync("c-co", Request(Guid.NewGuid()) with { CompanyCode = "zz" });

        var answer = (QuotationAnswered)published.Single().Data;
        (answer.CompanyCode, answer.Accepted).ShouldBe(("ZZ", false));
    }

    [Fact]
    public async Task ApprovingTheOrderMadeFromACrmQuotationReportsItAndAnyOtherOrderDoesNot()
    {
        await SeedAsync("c-won");
        var key = Guid.NewGuid();
        await AskAsync("c-won", Request(key));

        OrderDto order;
        await using (var context = database.For("c-won"))
        {
            var orders = new Orders(context, "mona");
            var q = (await context.Quotations.SingleAsync(Ct));
            var sent = (await orders.SendQuotation.Handle(new SendQuotationCommand("HQ", q.Id, q.Version), Ct)).Value;
            var converted = (await orders.Convert.Handle(new ConvertQuotationCommand("HQ", sent.Id, sent.Version), Ct)).Value;
            order = (await orders.Submit.Handle(new SubmitOrderCommand("HQ", converted.Id, converted.Version), Ct)).Value;
        }

        await using (var context = database.For("c-won"))
        {
            var orders = new Orders(context, "sara");
            var approved = (await orders.Approve.Handle(new ApproveOrderCommand("HQ", order.Id, order.Version), Ct)).Value;

            var told = (QuotationOrderApproved)orders.Events.Published.Single(e => e.Type == SalesEvents.QuotationOrderApproved).Data;
            (told.Key, told.CompanyCode, told.OrderNumber, told.QuotationNumber).ShouldBe((key, "HQ", approved.Number, approved.QuotationNumber));
        }

        // An ordinary order, and a submitted one, say nothing to CRM.
        var plain = await ApprovedAsync("c-plain");
        plain.QuotationNumber.ShouldBeNull();
        await using var check = database.For("c-plain");
        var events = new Orders(check, "sara").Events;
        events.Published.ShouldBeEmpty();
    }
}
