using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Ardalis.Result;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.Data.Messaging;
using ModularBlazor.Module.ERP.Sales.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Sales.Core.ItemAggregate;
using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;
using ModularBlazor.Module.ERP.Sales.Core.PartyAggregate;
using ModularBlazor.Module.ERP.Sales.Core.QuotationAggregate;
using ModularBlazor.Module.ERP.Sales.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Sales.Infrastructure.Data;
using ModularBlazor.Module.ERP.Sales.UseCases;
using ModularBlazor.Module.ERP.Sales.UseCases.Orders;
using ModularBlazor.Module.ERP.Sales.UseCases.Parties;

namespace ModularBlazor.Module.ERP.Sales.IntegrationTests.Data;

/// <summary>
/// Replay with the platform's real integration events and outbox: the events it writes are the ones the order's last change wrote (the same builder), for orders that
/// have a number only, and nothing else changes.
/// </summary>
public sealed partial class OrderFlowTests
{
    private static IntegrationEvents<SalesDbContext> RealEvents(SalesDbContext context) =>
        new(context, new IntegrationEventContext(), new IntegrationEventsSettings<SalesDbContext>(new IntegrationEventsOptions { Source = "erp-sales" }));

    /// <summary>Submits or approves with the real events (the other tests record them in a fake), so the outbox holds what the order's changes wrote.</summary>
    private async Task<OrderDto> WrittenStepAsync(string tenant, OrderDto order, string step, string user)
    {
        await using var context = database.For(tenant);
        var events = RealEvents(context);
        var repository = new EfRepository<SalesOrder>(context);
        var result = step == "submit"
            ? await new SubmitOrderHandler(repository, new CustomerDirectory(new EfRepository<PartyCopy>(context), new NoParties()), new EfRepository<ItemCopy>(context),
                new SalesNumbers(context), new Transactions(context), events, TimeProvider.System).Handle(new SubmitOrderCommand("HQ", order.Id, order.Version), Ct)
            : await new ApproveOrderHandler(repository, new EfRepository<ApprovalLimit>(context), new EfRepository<SalesSettings>(context),
                new CreditCheck(new EfRepository<PartyCopy>(context), repository, new FakeReceivables(0m)), new Caller(user), events, TimeProvider.System, new EfRepository<Quotation>(context))
                .Handle(new ApproveOrderCommand("HQ", order.Id, order.Version), Ct);
        result.IsSuccess.ShouldBeTrue(string.Join("; ", result.Errors));
        return result.Value;
    }

    /// <summary>A draft nobody submitted (no number), a submitted order and an approved one.</summary>
    private async Task MakeWrittenHistoryAsync(string tenant)
    {
        await EmptyOutboxAsync(tenant); // the tenants share one database: start without what other tests left
        await SeedAsync(tenant);
        await DraftAsync(tenant);
        await WrittenStepAsync(tenant, await DraftAsync(tenant), "submit", "mona");
        var approved = await WrittenStepAsync(tenant, await DraftAsync(tenant), "submit", "mona");
        await WrittenStepAsync(tenant, approved, "approve", "sara");
    }

    private async Task EmptyOutboxAsync(string tenant)
    {
        await using var context = database.For(tenant);
        await context.Set<OutboxMessage>().ExecuteDeleteAsync(Ct);
    }

    /// <summary>The newest order-changed event of each order in the outbox (its version is the highest), by subject, the data with numbers written alike.</summary>
    private async Task<SortedDictionary<string, string>> LatestOrderEventsAsync(string tenant)
    {
        await using var context = database.For(tenant);
        var rows = await context.Set<OutboxMessage>().ToListAsync(Ct);
        return new SortedDictionary<string, string>(rows.Select(r => IntegrationEnvelope.Parse(r.Envelope))
            .Where(e => e.Type == SalesEvents.OrderChanged)
            .GroupBy(e => e.Subject)
            .ToDictionary(g => g.Key, g => Canon(g.OrderByDescending(e => e.Data.GetProperty("version").GetInt32()).First().Data)));
    }

    private async Task<int> OrderEventCountAsync(string tenant)
    {
        await using var context = database.For(tenant);
        return (await context.Set<OutboxMessage>().Select(m => m.Type).ToListAsync(Ct)).Count(t => t == SalesEvents.OrderChanged);
    }

    private static string Canon(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Number => e.GetDecimal().ToString("0.############################", CultureInfo.InvariantCulture),
        JsonValueKind.Array => "[" + string.Join(",", e.EnumerateArray().Select(Canon)) + "]",
        JsonValueKind.Object => "{" + string.Join(",", e.EnumerateObject().Select(p => $"\"{p.Name}\":{Canon(p.Value)}")) + "}",
        _ => e.GetRawText()
    };

    private async Task<Result<ReplayEventsResult>> ReplayAsync(string tenant, string company = "HQ", int after = 0, int take = ReplayEventsHandler.DefaultTake)
    {
        await using var context = database.For(tenant);
        return await new ReplayEventsHandler(new EfRepository<SalesOrder>(context), new EfRepository<CompanyCopy>(context), RealEvents(context))
            .Handle(new ReplayEventsCommand(company, after, take), Ct);
    }

    private async Task<Dictionary<int, int>> VersionsAsync(string tenant)
    {
        await using var context = database.For(tenant);
        return await context.Set<SalesOrder>().ToDictionaryAsync(o => o.Id, o => o.Version, Ct);
    }

    [Fact]
    public async Task ReplaySendsTheEventTheLastChangeWroteForNumberedOrdersOnlyAndChangesNothing()
    {
        await MakeWrittenHistoryAsync("o-rpl1");
        var last = await LatestOrderEventsAsync("o-rpl1");
        last.Count.ShouldBe(2); // the submitted order and the approved one; the draft was never news
        last.Values.Count(d => d.Contains("\"status\":\"Approved\"")).ShouldBe(1);
        var versions = await VersionsAsync("o-rpl1");
        await EmptyOutboxAsync("o-rpl1"); // as if the past events were long gone (the outbox is emptied a week after sending)

        var replayed = await ReplayAsync("o-rpl1");

        replayed.IsSuccess.ShouldBeTrue(string.Join("; ", replayed.Errors));
        replayed.Value.ShouldBe(new ReplayEventsResult(2, null));
        (await OrderEventCountAsync("o-rpl1")).ShouldBe(2);
        var again = await LatestOrderEventsAsync("o-rpl1");
        again.Keys.ShouldBe(last.Keys);
        foreach (var (subject, data) in last) again[subject].ShouldBe(data, subject);
        (await VersionsAsync("o-rpl1")).ShouldBe(versions); // nothing but the outbox was written
    }

    [Fact]
    public async Task ReplayGoesByPageAndAPageEndsWhereTheNextBegins()
    {
        await MakeWrittenHistoryAsync("o-rpl2");
        await EmptyOutboxAsync("o-rpl2");

        var first = await ReplayAsync("o-rpl2", take: 1);
        first.IsSuccess.ShouldBeTrue();
        first.Value.Orders.ShouldBe(1);
        first.Value.Next.ShouldNotBeNull();

        var second = await ReplayAsync("o-rpl2", after: first.Value.Next!.Value, take: 1);
        second.Value.Orders.ShouldBe(1);
        second.Value.Next.ShouldNotBeNull(); // a full page: asked once more, it finds the end

        var third = await ReplayAsync("o-rpl2", after: second.Value.Next!.Value, take: 1);
        third.Value.ShouldBe(new ReplayEventsResult(0, null));
        (await LatestOrderEventsAsync("o-rpl2")).Count.ShouldBe(2);
        (await OrderEventCountAsync("o-rpl2")).ShouldBe(2); // each once: the pages do not overlap
    }

    [Fact]
    public async Task ACompanyThatIsNotKnownIsRefusedAndOneWithOnlyUnnumberedDraftsSendsNothing()
    {
        await EmptyOutboxAsync("o-rpl3");
        await SeedAsync("o-rpl3");
        await DraftAsync("o-rpl3");

        (await ReplayAsync("o-rpl3", "ZZ")).Status.ShouldBe(ResultStatus.NotFound);
        var none = await ReplayAsync("o-rpl3");

        none.IsSuccess.ShouldBeTrue();
        none.Value.ShouldBe(new ReplayEventsResult(0, null));
        (await OrderEventCountAsync("o-rpl3")).ShouldBe(0);
    }
}
