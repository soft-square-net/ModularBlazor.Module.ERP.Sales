using Ardalis.Result;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.SharedKernel;
using ModularBlazor.Module.ERP.Sales.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Sales.Core.ItemAggregate;
using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;
using ModularBlazor.Module.ERP.Sales.Core.PartyAggregate;
using ModularBlazor.Module.ERP.Sales.Core.PriceListAggregate;
using ModularBlazor.Module.ERP.Sales.Core.QuotationAggregate;
using ModularBlazor.Module.ERP.Sales.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Sales.Infrastructure.Data;
using ModularBlazor.Module.ERP.Sales.UseCases;
using ModularBlazor.Module.ERP.Sales.UseCases.Companies;
using ModularBlazor.Module.ERP.Sales.UseCases.Orders;
using ModularBlazor.Module.ERP.Sales.UseCases.Parties;
using ModularBlazor.Module.ERP.Sales.UseCases.PriceLists;
using ModularBlazor.Module.ERP.Sales.UseCases.Pricing;
using ModularBlazor.Module.ERP.Sales.UseCases.Quotations;
using ModularBlazor.Module.ERP.Sales.UseCases.Settings;

namespace ModularBlazor.Module.ERP.Sales.IntegrationTests.Data;

/// <summary>Sales orders, quotations and price lists as the handlers run them, on PostgreSQL. Each test uses a tenant of its own.</summary>
public sealed partial class OrderFlowTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly Day = new(2027, 3, 15);

    private async Task SeedAsync(string tenant)
    {
        await using var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "HQ", "HQ", "EGP", true, 1));
        context.Add(PartyCopy.Create("CUS1", "Client", "عميل", true, true, 1));
        context.Add(PartyCopy.Create("CUS2", "Idle Co", "خاملة", true, false, 1));
        context.Add(PartyCopy.Create("LIM1", "Limited", "محدود", true, true, 1, 1000m));
        context.Add(PartyCopy.Create("SUP1", "Paper Co", "شركة الورق", false, true, 1));
        context.Add(ItemCopy.Create("PEN", "Pen", "قلم", "PCS", true, Tracking.None, null, true, 1));
        context.Add(ItemCopy.Create("INK", "Ink", "حبر", "PCS", true, Tracking.None, null, true, 1));
        context.Add(ItemCopy.Create("OLD", "Old", "قديم", "PCS", true, Tracking.None, null, false, 1));
        await context.SaveChangesAsync(Ct);
    }

    private sealed class Orders(SalesDbContext context, string user, IReceivables? receivables = null)
    {
        public NoEvents Events { get; } = new();
        private CompanyDirectory Companies => new(new EfRepository<CompanyCopy>(context), new NoCompanies());
        private CustomerDirectory Customers => new(new EfRepository<PartyCopy>(context), new NoParties());
        private PriceBook Prices => new(new EfRepository<PriceList>(context), new EfRepository<CustomerPriceList>(context));

        public CreateOrderHandler Create => new(new EfRepository<SalesOrder>(context), Companies, Customers, new EfRepository<ItemCopy>(context), Prices, new Caller(user), TimeProvider.System);
        public UpdateOrderHandler Update => new(new EfRepository<SalesOrder>(context), Customers, new EfRepository<ItemCopy>(context), Prices, Events);
        public DeleteOrderHandler Delete => new(new EfRepository<SalesOrder>(context));
        public SubmitOrderHandler Submit => new(new EfRepository<SalesOrder>(context), Customers, new EfRepository<ItemCopy>(context), new SalesNumbers(context),
            new Transactions(context), Events, TimeProvider.System);
        public ApproveOrderHandler Approve => new(new EfRepository<SalesOrder>(context), new EfRepository<ApprovalLimit>(context), new EfRepository<SalesSettings>(context),
            new CreditCheck(new EfRepository<PartyCopy>(context), new EfRepository<SalesOrder>(context), receivables ?? new FakeReceivables(0m)), new Caller(user), Events, TimeProvider.System, new EfRepository<Quotation>(context));
        public QuotationRequestedHandler CrmRequest => new(new EfRepository<Quotation>(context), Companies, Customers, new EfRepository<ItemCopy>(context), Prices, Events, TimeProvider.System);
        public ReturnOrderHandler Return => new(new EfRepository<SalesOrder>(context), Events);
        public ReviseOrderHandler Revise => new(new EfRepository<SalesOrder>(context), Events);
        public CancelOrderHandler Cancel => new(new EfRepository<SalesOrder>(context), Events);
        public GetOrderHandler Get => new(new EfRepository<SalesOrder>(context));
        public ListOrdersHandler List => new(new EfRepository<SalesOrder>(context));
        public SetApprovalLimitHandler SetLimit => new(new EfRepository<ApprovalLimit>(context), new EfRepository<ApprovalLimit>(context), new EfRepository<SalesSettings>(context), Companies);
        public UpdateSettingsHandler Settings => new(new EfRepository<SalesSettings>(context), new EfRepository<SalesSettings>(context), new EfRepository<ApprovalLimit>(context), Companies, Events);

        public CreatePriceListHandler CreateList => new(new EfRepository<PriceList>(context), Companies);
        public SetCustomerPriceListHandler SetCustomerList => new(new EfRepository<CustomerPriceList>(context), new EfRepository<PriceList>(context), Companies, Customers);
        public CreateQuotationHandler CreateQuotation => new(new EfRepository<Quotation>(context), Companies, Customers, new EfRepository<ItemCopy>(context), Prices, new Caller(user), TimeProvider.System);
        public SendQuotationHandler SendQuotation => new(new EfRepository<Quotation>(context), Customers, new EfRepository<ItemCopy>(context), new SalesNumbers(context), new Transactions(context), TimeProvider.System);
        public AcceptQuotationHandler AcceptQuotation => new(new EfRepository<Quotation>(context), TimeProvider.System);
        public DeclineQuotationHandler DeclineQuotation => new(new EfRepository<Quotation>(context), TimeProvider.System);
        public GetQuotationHandler GetQuotation => new(new EfRepository<Quotation>(context), TimeProvider.System);
        public ConvertQuotationHandler Convert => new(new EfRepository<Quotation>(context), new EfRepository<SalesOrder>(context), Companies, Customers, new EfRepository<ItemCopy>(context),
            new Transactions(context), new Caller(user), TimeProvider.System);
    }

    private static OrderBody Body(string customer = "CUS1", params SalesLineInput[] lines) =>
        new(customer, null, Day, null, "R1", null, lines.Length == 0 ? [new SalesLineInput(null, "PEN", null, 10, 5m)] : lines);

    private async Task<OrderDto> DraftAsync(string tenant, OrderBody? body = null)
    {
        await using var context = database.For(tenant);
        var made = await new Orders(context, "mona").Create.Handle(new CreateOrderCommand("HQ", body ?? Body()), Ct);
        made.IsSuccess.ShouldBeTrue(string.Join("; ", made.Errors));
        return made.Value;
    }

    private async Task<Result<OrderDto>> StepAsync(string tenant, OrderDto order, string step, string user = "mona", string? reason = null, IReceivables? receivables = null)
    {
        await using var context = database.For(tenant);
        var orders = new Orders(context, user, receivables);
        return step switch
        {
            "submit" => await orders.Submit.Handle(new SubmitOrderCommand("HQ", order.Id, order.Version), Ct),
            "approve" => await orders.Approve.Handle(new ApproveOrderCommand("HQ", order.Id, order.Version), Ct),
            "return" => await orders.Return.Handle(new ReturnOrderCommand("HQ", order.Id, order.Version, reason), Ct),
            "revise" => await orders.Revise.Handle(new ReviseOrderCommand("HQ", order.Id, order.Version), Ct),
            "cancel" => await orders.Cancel.Handle(new CancelOrderCommand("HQ", order.Id, order.Version), Ct),
            _ => throw new ArgumentException(step)
        };
    }

    private async Task<OrderDto> OkAsync(string tenant, OrderDto order, string step, string user = "mona")
    {
        var result = await StepAsync(tenant, order, step, user);
        result.IsSuccess.ShouldBeTrue(string.Join("; ", result.Errors));
        return result.Value;
    }

    [Fact]
    public async Task ADraftTakesNoNumberAndSubmittingNumbersItWithoutGaps()
    {
        await SeedAsync("o-num");
        var first = await DraftAsync("o-num");
        var second = await DraftAsync("o-num");
        var dropped = await DraftAsync("o-num");
        first.Number.ShouldBeNull();

        (await OkAsync("o-num", first, "submit")).Number.ShouldBe($"SO-{DateTime.UtcNow.Year}-000001");
        await using (var context = database.For("o-num"))
            (await new Orders(context, "mona").Delete.Handle(new DeleteOrderCommand("HQ", dropped.Id, dropped.Version), Ct)).IsSuccess.ShouldBeTrue();
        (await OkAsync("o-num", second, "submit")).Number.ShouldBe($"SO-{DateTime.UtcNow.Year}-000002");
    }

    [Fact]
    public async Task ASubmittedOrderIsApprovedAndPublishesItsChanges()
    {
        await SeedAsync("o-flow");
        var order = await OkAsync("o-flow", await DraftAsync("o-flow"), "submit");

        await using var context = database.For("o-flow");
        var orders = new Orders(context, "sara");
        var approved = await orders.Approve.Handle(new ApproveOrderCommand("HQ", order.Id, order.Version), Ct);

        approved.IsSuccess.ShouldBeTrue(string.Join("; ", approved.Errors));
        (approved.Value.Status, approved.Value.ApprovedBy, approved.Value.Total).ShouldBe((OrderStatus.Approved, "sara", 50m));
        var published = orders.Events.Published.Select(p => p.Data).OfType<OrderChanged>().Single();
        (published.Status, published.Number, published.Lines.Single().Quantity).ShouldBe(("Approved", order.Number, 10m));
    }

    private async Task PriceListsAsync(string tenant)
    {
        await using var context = database.For(tenant);
        var orders = new Orders(context, "admin");
        (await orders.CreateList.Handle(new CreatePriceListCommand("HQ", "RETAIL", new PriceListBody("Retail", "تجزئة", true, true,
            [new("PEN", 5m, 0m, null, null), new("PEN", 4m, 100m, null, null)])), Ct)).IsSuccess.ShouldBeTrue();
        (await orders.CreateList.Handle(new CreatePriceListCommand("HQ", "VIP", new PriceListBody("VIP", null, true, false, [new("PEN", 3m, 0m, null, null)])), Ct)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task ALineWithNoPriceTakesTheDefaultListsPriceAndAQuantityBreakApplies()
    {
        await SeedAsync("o-price");
        await PriceListsAsync("o-price");

        var order = await DraftAsync("o-price", Body("CUS1", new SalesLineInput(null, "PEN", null, 10), new SalesLineInput(null, "INK", null, 1, 2m)));
        order.PriceListCode.ShouldBe("RETAIL");
        order.Lines.Select(l => (l.ItemCode, l.UnitPrice, l.ListPrice, l.OverrideReason)).ShouldBe([("PEN", 5m, (decimal?)5m, (string?)null), ("INK", 2m, (decimal?)null, (string?)null)]);

        var bulk = await DraftAsync("o-price", Body("CUS1", new SalesLineInput(null, "PEN", null, 100)));
        bulk.Lines[0].UnitPrice.ShouldBe(4m);
    }

    [Fact]
    public async Task ACustomersOwnListWinsAndAnotherPriceNeedsAReason()
    {
        await SeedAsync("o-own");
        await PriceListsAsync("o-own");
        await using (var context = database.For("o-own"))
            (await new Orders(context, "admin").SetCustomerList.Handle(new SetCustomerPriceListCommand("HQ", "CUS1", "VIP", 0), Ct)).IsSuccess.ShouldBeTrue();

        (await DraftAsync("o-own", Body("CUS1", new SalesLineInput(null, "PEN", null, 10)))).Lines[0].UnitPrice.ShouldBe(3m); // VIP, not the default

        await using var check = database.For("o-own");
        var orders = new Orders(check, "mona");
        (await Should.ThrowAsync<DomainException>(() => orders.Create.Handle(new CreateOrderCommand("HQ", Body("CUS1", new SalesLineInput(null, "PEN", null, 1, 2m))), Ct).AsTask()))
            .Message.ShouldContain("say why");
        var cheaper = await orders.Create.Handle(new CreateOrderCommand("HQ", Body("CUS1", new SalesLineInput(null, "PEN", null, 1, 2m, "loyal customer"))), Ct);
        (cheaper.Value.Lines[0].UnitPrice, cheaper.Value.Lines[0].ListPrice, cheaper.Value.Lines[0].OverrideReason).ShouldBe((2m, (decimal?)3m, "loyal customer"));
    }

    [Fact]
    public async Task AnItemWithNoPriceAnywhereIsRefusedUnlessAPriceIsTyped()
    {
        await SeedAsync("o-noprice");
        await PriceListsAsync("o-noprice");
        await using var context = database.For("o-noprice");
        var orders = new Orders(context, "mona");

        var refused = await orders.Create.Handle(new CreateOrderCommand("HQ", Body("CUS1", new SalesLineInput(null, "INK", null, 1))), Ct);

        refused.IsSuccess.ShouldBeFalse();
        (refused.ValidationErrors.Select(e => e.ErrorMessage).Concat(refused.Errors).Single()).ShouldContain("INK");
    }

    private static QuotationBody QuotationOf(params SalesLineInput[] lines)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return new("CUS1", null, today, today.AddDays(30), "Q1", null, lines.Length == 0 ? [new SalesLineInput(null, "PEN", null, 10)] : lines);
    }

    [Fact]
    public async Task AQuotationIsNumberedWhenSentAndMadeIntoADraftOrderCopyingItsLines()
    {
        await SeedAsync("q-flow");
        await PriceListsAsync("q-flow");
        QuotationDto quotation;
        var orderId = 0;
        await using (var context = database.For("q-flow"))
        {
            var orders = new Orders(context, "mona");
            quotation = (await orders.CreateQuotation.Handle(new CreateQuotationCommand("HQ", QuotationOf(new SalesLineInput(null, "PEN", null, 10), new SalesLineInput(null, "INK", null, 2, 1.5m))), Ct)).Value;
            quotation.Number.ShouldBeNull();
            quotation = (await orders.SendQuotation.Handle(new SendQuotationCommand("HQ", quotation.Id, quotation.Version), Ct)).Value;
        }
        quotation.Number.ShouldBe($"QT-{DateTime.UtcNow.Year}-000001");
        quotation.Status.ShouldBe(QuotationStatus.Sent);

        await using (var context = database.For("q-flow"))
        {
            var orders = new Orders(context, "mona");
            quotation = (await orders.AcceptQuotation.Handle(new AcceptQuotationCommand("HQ", quotation.Id, quotation.Version), Ct)).Value;
            var made = await orders.Convert.Handle(new ConvertQuotationCommand("HQ", quotation.Id, quotation.Version), Ct);

            made.IsSuccess.ShouldBeTrue(string.Join("; ", made.Errors));
            orderId = made.Value.Id;
            (made.Value.Status, made.Value.QuotationNumber, made.Value.CustomerCode, made.Value.Total).ShouldBe((OrderStatus.Draft, quotation.Number, "CUS1", 53m));
            made.Value.Lines.Select(l => (l.ItemCode, l.Quantity, l.UnitPrice)).ShouldBe([("PEN", 10m, 5m), ("INK", 2m, 1.5m)]);
        }

        await using var check = database.For("q-flow");
        var saved = (await new Orders(check, "mona").GetQuotation.Handle(new GetQuotationQuery("HQ", quotation.Id), Ct)).Value;
        (saved.Status, saved.OrderId).ShouldBe((QuotationStatus.Converted, (int?)orderId));
        (await Should.ThrowAsync<DomainException>(() => new Orders(check, "mona").Convert.Handle(new ConvertQuotationCommand("HQ", saved.Id, saved.Version), Ct).AsTask())).Message.ShouldContain("cannot be made into an order"); // only once
    }

    [Fact]
    public async Task ADeclinedQuotationIsNotConvertedAndADraftOneIsNotSentWithoutLines()
    {
        await SeedAsync("q-no");
        await PriceListsAsync("q-no");
        await using var context = database.For("q-no");
        var orders = new Orders(context, "mona");
        var quotation = (await orders.CreateQuotation.Handle(new CreateQuotationCommand("HQ", QuotationOf()), Ct)).Value;
        quotation = (await orders.SendQuotation.Handle(new SendQuotationCommand("HQ", quotation.Id, quotation.Version), Ct)).Value;
        quotation = (await orders.DeclineQuotation.Handle(new DeclineQuotationCommand("HQ", quotation.Id, quotation.Version), Ct)).Value;

        quotation.Status.ShouldBe(QuotationStatus.Declined);
        await Should.ThrowAsync<DomainException>(() => orders.Convert.Handle(new ConvertQuotationCommand("HQ", quotation.Id, quotation.Version), Ct).AsTask());
    }

    [Fact]
    public async Task AnApproversOwnLimitWinsOverTheCompanyDefaultAndNoLimitMeansAny()
    {
        await SeedAsync("o-limit");
        await using (var context = database.For("o-limit"))
        {
            var orders = new Orders(context, "admin");
            (await orders.Settings.Handle(new UpdateSettingsCommand("HQ", 0, 20m), Ct)).IsSuccess.ShouldBeTrue();
            (await orders.SetLimit.Handle(new SetApprovalLimitCommand("HQ", "boss", 0, null), Ct)).IsSuccess.ShouldBeTrue();
            (await orders.SetLimit.Handle(new SetApprovalLimitCommand("HQ", "clerk", 0, 100m), Ct)).Value.Limits.Count.ShouldBe(2);
        }
        var order = await OkAsync("o-limit", await DraftAsync("o-limit"), "submit"); // total 50

        (await Should.ThrowAsync<DomainException>(() => StepAsync("o-limit", order, "approve", "nobody"))).Message.ShouldContain("above your approval limit of 20");
        var approved = await OkAsync("o-limit", order, "approve", "clerk"); // 100 covers 50
        approved.Status.ShouldBe(OrderStatus.Approved);

        var big = await OkAsync("o-limit", await DraftAsync("o-limit", Body("CUS1", new SalesLineInput(null, "PEN", null, 100, 5m))), "submit"); // 500
        (await Should.ThrowAsync<DomainException>(() => StepAsync("o-limit", big, "approve", "clerk"))).Message.ShouldContain("above your approval limit of 100");
        (await OkAsync("o-limit", big, "approve", "boss")).Status.ShouldBe(OrderStatus.Approved);
    }

    [Fact]
    public async Task ASentBackOrderIsEditedAndSubmittedAgainKeepingItsNumber()
    {
        await SeedAsync("o-back");
        var order = await OkAsync("o-back", await DraftAsync("o-back"), "submit");

        await using (var context = database.For("o-back"))
        {
            var sent = await new Orders(context, "sara").Return.Handle(new ReturnOrderCommand("HQ", order.Id, order.Version, "too dear"), Ct);
            (sent.Value.Status, sent.Value.ReturnReason).ShouldBe((OrderStatus.Draft, "too dear"));
            order = sent.Value;
        }
        await using (var context = database.For("o-back"))
            order = (await new Orders(context, "mona").Update.Handle(new UpdateOrderCommand("HQ", order.Id, order.Version, Body("CUS1", new SalesLineInput(1, "PEN", null, 10, 4m))), Ct)).Value;

        var again = await OkAsync("o-back", order, "submit");
        (again.Number, again.Status, again.Total, again.ReturnReason).ShouldBe((order.Number, OrderStatus.Submitted, 40m, (string?)null));
    }

    [Fact]
    public async Task ARevisionReopensAnApprovedOrderAndNeedsApprovalAgain()
    {
        await SeedAsync("o-rev");
        var approved = await OkAsync("o-rev", await OkAsync("o-rev", await DraftAsync("o-rev"), "submit"), "approve", "sara");

        var revised = await OkAsync("o-rev", approved, "revise");
        (revised.Status, revised.Revision, revised.Number, revised.ApprovedBy).ShouldBe((OrderStatus.Draft, 1, approved.Number, (string?)null));
    }

    [Fact]
    public async Task ADraftWithAnUnknownInactiveItemOrAnotherKindOfCustomerIsRefused()
    {
        await SeedAsync("o-bad");
        await using var context = database.For("o-bad");
        var orders = new Orders(context, "mona");

        (await orders.Create.Handle(new CreateOrderCommand("HQ", Body("CUS1", new SalesLineInput(null, "NOPE", null, 1, 1))), Ct)).ValidationErrors.Single().ErrorMessage.ShouldContain("There is no item NOPE");
        (await orders.Create.Handle(new CreateOrderCommand("HQ", Body("CUS1", new SalesLineInput(null, "OLD", null, 1, 1))), Ct)).ValidationErrors.Single().ErrorMessage.ShouldContain("not active");
        (await orders.Create.Handle(new CreateOrderCommand("HQ", Body("CUS2")), Ct)).ValidationErrors.Single().ErrorMessage.ShouldContain("not active");
        (await orders.Create.Handle(new CreateOrderCommand("HQ", Body("SUP1")), Ct)).ValidationErrors.Single().ErrorMessage.ShouldContain("not a customer");
        (await orders.Create.Handle(new CreateOrderCommand("HQ", Body("ZZZ")), Ct)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task AStaleVersionIsRefusedAndOnlyADraftNeverSubmittedIsDeleted()
    {
        await SeedAsync("o-stale");
        var order = await DraftAsync("o-stale");
        var submitted = await OkAsync("o-stale", order, "submit");

        (await StepAsync("o-stale", order, "submit")).Status.ShouldBe(ResultStatus.Conflict); // the version moved
        await using var context = database.For("o-stale");
        var refused = await new Orders(context, "mona").Delete.Handle(new DeleteOrderCommand("HQ", submitted.Id, submitted.Version), Ct);
        (refused.Status, refused.Errors.Single()).ShouldBe((ResultStatus.Conflict, "Only a draft that was never submitted is removed; cancel the order instead."));
    }

    [Fact]
    public async Task ACancelledOrderKeepsItsNumberAndTheListFiltersByStatus()
    {
        await SeedAsync("o-list");
        var one = await OkAsync("o-list", await DraftAsync("o-list"), "submit");
        await DraftAsync("o-list");
        var cancelled = await OkAsync("o-list", one, "cancel");

        cancelled.Status.ShouldBe(OrderStatus.Cancelled);
        await using var context = database.For("o-list");
        var list = new Orders(context, "mona").List;
        (await list.Handle(new ListOrdersQuery("HQ", null, null, 0, 10), Ct)).Value.Total.ShouldBe(2);
        (await list.Handle(new ListOrdersQuery("HQ", OrderStatus.Cancelled, null, 0, 10), Ct)).Value.Items.Single().Number.ShouldBe(one.Number);
        (await list.Handle(new ListOrdersQuery("HQ", null, "CUS2", 0, 10), Ct)).Value.Total.ShouldBe(0);
    }

    private sealed class Caller(string user) : IAccessScopes
    {
        public string? UserId => user;
        public Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> HasPermissionAsync(string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
        public Task<IReadOnlyList<string>> ScopesAsync(string permission, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>([]);
        public Task<IReadOnlyCollection<string>> PermissionsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyCollection<string>>([]);
        public Task<bool> UserHasPermissionAsync(string userId, string permission, IReadOnlyCollection<string>? resourceScopes = null, CancellationToken ct = default) => Task.FromResult(true);
    }

    /// <summary>What Finance would say a customer owes (or that it cannot be reached); counts the times it was asked.</summary>
    private sealed class FakeReceivables(decimal open, bool down = false) : IReceivables
    {
        public int Asked { get; private set; }

        public Task<decimal> OpenBalanceAsync(string company, string customer, CancellationToken ct)
        {
            Asked++;
            return down ? throw new FinanceUnavailableException("Finance is down.") : Task.FromResult(open);
        }
    }

    public sealed class NoEvents : IIntegrationEvents
    {
        public List<(string Type, object Data)> Published { get; } = [];

        public IntegrationEnvelope Publish(string type, object data, string subject, string? unitPath = null, string? orgId = null)
        {
            Published.Add((type, data));
            return null!;
        }
    }

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private sealed class NoParties : IPartyLookup
    {
        public Task<PartyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<PartyInfo?>(null);
    }
}
