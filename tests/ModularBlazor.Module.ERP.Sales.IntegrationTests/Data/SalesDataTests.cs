using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Sales.Core.ItemAggregate;
using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;
using ModularBlazor.Module.ERP.Sales.Core.PartyAggregate;
using ModularBlazor.Module.ERP.Sales.Core.PriceListAggregate;
using ModularBlazor.Module.ERP.Sales.Core.QuotationAggregate;
using ModularBlazor.Module.ERP.Sales.Core.SettingsAggregate;

namespace ModularBlazor.Module.ERP.Sales.IntegrationTests.Data;

/// <summary>The mappings and specifications on PostgreSQL. Each test uses a tenant of its own.</summary>
public sealed class SalesDataTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly Day = new(2027, 3, 15);

    [Fact]
    public async Task TheMigrationsBuildTheDatabaseTheModelDescribes()
    {
        await using var context = database.For("acme");

        (await context.Database.GetPendingMigrationsAsync(Ct)).ShouldBeEmpty();
        context.Database.HasPendingModelChanges().ShouldBeFalse();
    }

    private static PricedLine Line(string item, decimal quantity, decimal price, decimal? list = null, string? reason = null) => new(null, item, null, quantity, price, list, reason);

    [Fact]
    public async Task KeepsAnOrderWithItsLinesPricesAndVersion()
    {
        await using (var context = database.For("order"))
            await new EfRepository<SalesOrder>(context).AddAsync(SalesOrder.Create("HQ", "CUS1", "EGP", "RETAIL", "QT-1", Day, Day.AddDays(7), "R1", "note",
                [Line("PEN", 10, 4m, 5m, "loyal"), Line("INK", 2.5m, 1.123456m)], "mona", DateTimeOffset.UtcNow), Ct);

        await using (var context = database.For("order"))
        {
            var repository = new EfRepository<SalesOrder>(context);
            var order = (await repository.ListAsync(Ct)).Single();
            order.Submit("SO-2027-000001");
            order.Approve("sara", null, DateTimeOffset.UtcNow);
            await repository.UpdateAsync(order, Ct);
        }

        await using var read = database.For("order");
        var saved = (await new EfRepository<SalesOrder>(read).ListAsync(Ct)).Single();
        (saved.Number, saved.Status, saved.PriceListCode, saved.QuotationNumber, saved.PromisedDate).ShouldBe(("SO-2027-000001", OrderStatus.Approved, "RETAIL", "QT-1", (DateOnly?)Day.AddDays(7)));
        saved.Lines.OrderBy(l => l.LineNumber).Select(l => (l.LineNumber, l.ItemCode, l.Quantity, l.UnitPrice, l.ListPrice, l.OverrideReason)).ShouldBe(
            [(1, "PEN", 10m, 4m, (decimal?)5m, (string?)"loyal"), (2, "INK", 2.5m, 1.123456m, (decimal?)null, (string?)null)]);
        saved.Total.ShouldBe(42.8086m);
        saved.Version.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task KeepsAQuotationWithItsLinesAndTheOrderItBecame()
    {
        await using (var context = database.For("quote"))
            await new EfRepository<Quotation>(context).AddAsync(Quotation.Create("HQ", "CUS1", "EGP", "RETAIL", Day, Day.AddDays(30), "R", null, [Line("PEN", 2, 5m, 5m)], "mona", DateTimeOffset.UtcNow), Ct);

        await using (var context = database.For("quote"))
        {
            var repository = new EfRepository<Quotation>(context);
            var quotation = (await repository.ListAsync(Ct)).Single();
            quotation.Send("QT-2027-000001", Day);
            quotation.Convert(Day, 9);
            await repository.UpdateAsync(quotation, Ct);
        }

        await using var read = database.For("quote");
        var saved = (await new EfRepository<Quotation>(read).ListAsync(Ct)).Single();
        (saved.Number, saved.Status, saved.OrderId, saved.ValidUntil, saved.Total).ShouldBe(("QT-2027-000001", QuotationStatus.Converted, (int?)9, Day.AddDays(30), 10m));
        saved.Lines.Single().ListPrice.ShouldBe(5m);
    }

    [Fact]
    public async Task KeepsAPriceListWithItsLinesAndAssignsItToACustomerOnce()
    {
        await using (var context = database.For("prices"))
        {
            await new EfRepository<PriceList>(context).AddAsync(PriceList.Create("HQ", "RETAIL", "Retail", "تجزئة", "EGP", true,
                [new("PEN", 5m, 0m, null, null), new("PEN", 4m, 100m, Day, Day.AddDays(10))]), Ct);
            await new EfRepository<CustomerPriceList>(context).AddAsync(CustomerPriceList.Create("HQ", "cus1", "retail"), Ct);
        }

        await using var read = database.For("prices");
        var saved = (await new EfRepository<PriceList>(read).ListAsync(Ct)).Single();
        (saved.Code, saved.IsDefault, saved.Lines.Count).ShouldBe(("RETAIL", true, 2));
        saved.PriceFor("PEN", 100, Day).ShouldBe(4m);
        saved.PriceFor("PEN", 100, Day.AddDays(11)).ShouldBe(5m);
        (await new EfRepository<CustomerPriceList>(read).ListAsync(Ct)).Single().PriceListCode.ShouldBe("RETAIL");
        await Should.ThrowAsync<Exception>(async () =>
        {
            await using var context = database.For("prices");
            await new EfRepository<CustomerPriceList>(context).AddAsync(CustomerPriceList.Create("HQ", "CUS1", "OTHER"), Ct);
        });
    }

    [Fact]
    public async Task ALostRaceOnAnOrderIsRefused()
    {
        await using (var context = database.For("race"))
            await new EfRepository<SalesOrder>(context).AddAsync(SalesOrder.Create("HQ", "CUS1", "EGP", null, null, Day, null, null, null, [Line("PEN", 1, 1)], "m", DateTimeOffset.UtcNow), Ct);

        await using var first = database.For("race");
        await using var second = database.For("race");
        var one = (await new EfRepository<SalesOrder>(first).ListAsync(Ct)).Single();
        var two = (await new EfRepository<SalesOrder>(second).ListAsync(Ct)).Single();
        one.Update("CUS1", null, Day, null, "first", null, [new(1, "PEN", null, 1, 1, null, null)]);
        two.Update("CUS1", null, Day, null, "second", null, [new(1, "PEN", null, 1, 1, null, null)]);
        await new EfRepository<SalesOrder>(first).UpdateAsync(one, Ct);

        await Should.ThrowAsync<DbUpdateConcurrencyException>(() => new EfRepository<SalesOrder>(second).UpdateAsync(two, Ct));
    }

    [Fact]
    public async Task SettingsAndLimitsAreOnePerCompanyAndUser()
    {
        await using (var context = database.For("settings"))
        {
            await new EfRepository<SalesSettings>(context).AddAsync(SalesSettings.Create("HQ", 1000m), Ct);
            await new EfRepository<ApprovalLimit>(context).AddAsync(ApprovalLimit.Create("HQ", "sara", 500m), Ct);
        }

        await using var read = database.For("settings");
        var saved = (await new EfRepository<SalesSettings>(read).FirstOrDefaultAsync(new SalesSettingsSpec("HQ"), Ct))!;
        saved.DefaultApprovalLimit.ShouldBe(1000m);
        (await new EfRepository<ApprovalLimit>(read).FirstOrDefaultAsync(new ApprovalLimitOfUserSpec("HQ", "sara"), Ct))!.Limit.ShouldBe(500m);
        await Should.ThrowAsync<Exception>(async () =>
        {
            await using var context = database.For("settings");
            await new EfRepository<ApprovalLimit>(context).AddAsync(ApprovalLimit.Create("HQ", "sara", null), Ct);
        });
    }

    [Fact]
    public async Task CustomersPageAndSearchAndLeaveOutCustomers()
    {
        await using (var context = database.For("parties"))
            await new EfRepository<PartyCopy>(context).AddRangeAsync(
            [
                PartyCopy.Create("A", "Alpha", "ألفا", true, true, 1),
                PartyCopy.Create("B", "Beta", "بيتا", true, true, 1),
                PartyCopy.Create("C", "Supplier", "مورد", false, true, 1)
            ], Ct);

        await using var read = database.For("parties");
        var repository = new EfRepository<PartyCopy>(read);

        (await repository.ListAsync(new CustomersPageSpec(null, 1, 10), Ct)).Select(p => p.Code).ShouldBe(["A", "B"]);
        (await repository.ListAsync(new CustomersPageSpec(null, 2, 1), Ct)).Select(p => p.Code).ShouldBe(["B"]);
        (await repository.ListAsync(new CustomersPageSpec("بيت", 1, 10), Ct)).Select(p => p.Code).ShouldBe(["B"]);
    }

    [Fact]
    public async Task ItemCopiesPageAndSearch()
    {
        await using (var context = database.For("items"))
            await new EfRepository<ItemCopy>(context).AddRangeAsync(
            [
                ItemCopy.Create("A", "Alpha", "ألفا", "PCS", true, Tracking.None, "111", true, 1),
                ItemCopy.Create("S", "Service", "خدمة", "HOUR", false, Tracking.None, null, true, 1)
            ], Ct);

        await using var read = database.For("items");
        var repository = new EfRepository<ItemCopy>(read);

        (await repository.CountAsync(new ItemCopiesPageSpec(null, true, 1, 10), Ct)).ShouldBe(1);
        (await repository.ListAsync(new ItemCopiesPageSpec("111", false, 1, 10), Ct)).Single().Code.ShouldBe("A");
    }
}
