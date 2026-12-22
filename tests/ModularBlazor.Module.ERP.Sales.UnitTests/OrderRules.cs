using ModularBlazor.Module.ERP.Sales.Core;
using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;
using ModularBlazor.Module.ERP.Sales.Core.PriceListAggregate;
using ModularBlazor.Module.ERP.Sales.Core.QuotationAggregate;
using ModularBlazor.Module.ERP.Sales.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Sales.UseCases.Pricing;

namespace ModularBlazor.Module.ERP.Sales.UnitTests;

/// <summary>A sales order: writing, pricing, submitting, approving within a limit, revising.</summary>
public sealed class OrderRules
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Day = new(2027, 3, 1);

    private static PricedLine Line(string item, decimal quantity, decimal price, int? number = null, decimal? list = null, string? reason = null) =>
        new(number, item, null, quantity, price, list ?? price, reason);

    private static SalesOrder Draft(params PricedLine[] lines) =>
        SalesOrder.Create("hq", "cus1", "EGP", null, null, Day, null, " PO-77 ", null, lines.Length == 0 ? [Line("PEN", 10, 5m)] : lines, "mona", Now);

    private static SalesOrder Approved(params PricedLine[] lines)
    {
        var order = Draft(lines);
        order.Submit("SO-2027-000001");
        order.Approve("sara", null, Now);
        return order;
    }

    [Fact]
    public void ADraftHasNoNumberAndKnowsItsTotal()
    {
        var order = Draft(Line("PEN", 10, 5m), Line("INK", 3, 2.5m));

        (order.Status, order.Number, order.CompanyCode, order.CustomerCode, order.Reference).ShouldBe((OrderStatus.Draft, (string?)null, "HQ", "CUS1", "PO-77"));
        order.Total.ShouldBe(57.5m);
        order.Lines.Select(l => l.LineNumber).ShouldBe([1, 2]);
    }

    [Theory]
    [InlineData(0, 1, "more than zero")]
    [InlineData(-1, 1, "more than zero")]
    [InlineData(1.00001, 1, "at most 4 decimals")]
    [InlineData(1, -1, "not negative")]
    public void ABadLineIsRefused(double quantity, double price, string message) =>
        Should.Throw<DomainException>(() => Draft(Line("PEN", (decimal)quantity, (decimal)price))).Message.ShouldContain(message);

    [Fact]
    public void ThePriceMayDifferFromTheListOnlyWithAReason()
    {
        Should.Throw<DomainException>(() => Draft(Line("PEN", 1, 4m, list: 5m))).Message.ShouldContain("say why");

        var line = Draft(Line("PEN", 1, 4m, list: 5m, reason: " loyal customer ")).Lines[0];
        (line.UnitPrice, line.ListPrice, line.OverrideReason).ShouldBe((4m, (decimal?)5m, "loyal customer"));

        // The list's own price needs no reason, and a stray one is dropped.
        Draft(Line("PEN", 1, 5m, list: 5m, reason: "unneeded")).Lines[0].OverrideReason.ShouldBeNull();
    }

    [Fact]
    public void AnItemWithNoListPriceTakesTheTypedPriceWithoutAReason()
    {
        var line = Draft(new PricedLine(null, "PEN", null, 1, 4m, null, null)).Lines[0];

        (line.UnitPrice, line.ListPrice, line.OverrideReason).ShouldBe((4m, (decimal?)null, (string?)null));
    }

    [Fact]
    public void TheSameItemMayBeSoldOnTwoLinesAndAnOrderNeedsALineToBeSubmitted()
    {
        Draft(Line("PEN", 1, 1), Line("PEN", 2, 3)).Lines.Count.ShouldBe(2);
        var empty = SalesOrder.Create("HQ", "S", "EGP", null, null, Day, null, null, null, [], "mona", Now);
        Should.Throw<DomainException>(() => empty.Submit("SO-1")).Message.ShouldContain("at least one line");
    }

    [Fact]
    public void ThePromisedDateIsNotBeforeTheOrderDate() =>
        Should.Throw<DomainException>(() => SalesOrder.Create("HQ", "S", "EGP", null, null, Day, Day.AddDays(-1), null, null, [Line("PEN", 1, 1)], "mona", Now))
            .Message.ShouldContain("not before the order date");

    [Fact]
    public void SubmittingNumbersTheOrderOnceAndAFirstSubmissionNeedsANumber()
    {
        var order = Draft();
        Should.Throw<InvalidOperationException>(() => order.Submit(null));

        order.Submit("SO-2027-000001");
        order.Number.ShouldBe("SO-2027-000001");
        order.Return("price too high");
        (order.Status, order.ReturnReason).ShouldBe((OrderStatus.Draft, "price too high"));
        order.NeedsNumber.ShouldBeFalse();

        order.Submit(null);
        (order.Status, order.Number, order.ReturnReason).ShouldBe((OrderStatus.Submitted, "SO-2027-000001", (string?)null));
    }

    [Fact]
    public void AnApproverWhoseLimitIsBelowTheTotalIsRefusedAndOneAtItOrWithoutOneIsNot()
    {
        var order = Draft(Line("PEN", 10, 5m));
        order.Submit("SO-1");

        Should.Throw<DomainException>(() => order.Approve("sara", 49.99m, Now)).Message.ShouldContain("above your approval limit");
        order.Status.ShouldBe(OrderStatus.Submitted);

        order.Approve("sara", 50m, Now);
        (order.Status, order.ApprovedBy, order.ApprovedAt).ShouldBe((OrderStatus.Approved, "sara", (DateTimeOffset?)Now));
    }

    [Fact]
    public void OnlyASubmittedOrderIsApprovedAndOnlyADraftIsChanged()
    {
        var order = Draft();
        Should.Throw<DomainException>(() => order.Approve("sara", null, Now)).Message.ShouldContain("cannot be approved");
        order.Submit("SO-1");
        Should.Throw<DomainException>(() => order.Update("S", null, Day, null, null, null, [Line("PEN", 1, 1)])).Message.ShouldContain("cannot be changed");
    }

    [Fact]
    public void RevisingReopensAnApprovedOrderAsADraftThatNeedsApprovalAgain()
    {
        var order = Approved();

        order.Revise();

        (order.Status, order.Revision, order.ApprovedBy, order.Number).ShouldBe((OrderStatus.Draft, 1, (string?)null, "SO-2027-000001"));
        order.Update("CUS2", null, Day, null, null, null, [Line("PEN", 20, 5m, 1)]);
        order.Submit(null);
        order.Approve("sara", null, Now);
        (order.Status, order.Total, order.CustomerCode).ShouldBe((OrderStatus.Approved, 100m, "CUS2"));
    }

    [Fact]
    public void ALineMayBeRemovedInADraftAndItsNumberIsNotReused()
    {
        var order = Draft(Line("PEN", 1, 1), Line("INK", 1, 1));
        order.Update("S", null, Day, null, null, null, [Line("INK", 1, 1, 2)]);
        order.Update("S", null, Day, null, null, null, [Line("INK", 1, 1, 2), Line("CAP", 1, 1)]);

        order.Lines.Select(l => (l.LineNumber, l.ItemCode)).ShouldBe([(2, "INK"), (3, "CAP")]);
    }

    [Fact]
    public void ChangingTheItemOfALineGivesItsNumberToTheNewItem()
    {
        var order = Draft(Line("PEN", 1, 1), Line("INK", 1, 1));

        order.Update("S", null, Day, null, null, null, [Line("PEN", 1, 1, 1), Line("CAP", 3, 2, 2)]);

        order.Lines.Select(l => (l.LineNumber, l.ItemCode, l.Quantity)).OrderBy(l => l.LineNumber).ToList().ShouldBe([(1, "PEN", 1m), (2, "CAP", 3m)]);
        Should.Throw<DomainException>(() => order.Update("S", null, Day, null, null, null, [Line("PEN", 1, 1, 9)])).Message.ShouldContain("no line 9");
    }

    [Fact]
    public void CancellingAndClosing()
    {
        var cancelled = Approved();
        cancelled.Cancel();
        cancelled.Status.ShouldBe(OrderStatus.Cancelled);
        Should.Throw<DomainException>(() => cancelled.Revise()).Message.ShouldContain("cannot be revised");

        var closed = Approved();
        closed.Close();
        closed.Status.ShouldBe(OrderStatus.Closed);
        Should.Throw<DomainException>(() => closed.Cancel()).Message.ShouldContain("cannot be cancelled");
    }

    [Fact]
    public void TheSettingsKeepTheLimitInRange()
    {
        var settings = SalesSettings.Create("hq", 1000m);
        (settings.CompanyCode, settings.DefaultApprovalLimit).ShouldBe(("HQ", (decimal?)1000m));
        Should.Throw<DomainException>(() => settings.Update(-1m)).Message.ShouldContain("not negative");
        settings.Update(null);
        (settings.DefaultApprovalLimit, settings.Version).ShouldBe(((decimal?)null, 1));
        ApprovalLimit.Create("hq", " sara ", 500m).UserId.ShouldBe("sara");
        Should.Throw<DomainException>(() => ApprovalLimit.Create("hq", " ", 1m));
    }

    [Fact]
    public void DocumentsAreNumberedWithTheirOwnPrefix()
    {
        SalesCounter.Format(SalesDocumentTypes.Prefix(SalesDocumentTypes.Order), 2027, 12).ShouldBe("SO-2027-000012");
        SalesCounter.Format(SalesDocumentTypes.Prefix(SalesDocumentTypes.Quotation), 2027, 3).ShouldBe("QT-2027-000003");
    }
    // ---- Invoicing and what an order may still add to what a customer owes ----

    [Fact]
    public void AnInvoiceIsRecordedOnceAndDoesNotMoveTheStatus()
    {
        var order = Approved(Line("PEN", 10, 5m));
        order.ApplyDelivery("ISS-1", [Out(1, "PEN", 10)]);
        var version = order.Version;

        order.ApplyInvoice("INV-1", [new SalesOrder.InvoicedLine(1, 6)]).ShouldBeTrue();
        order.ApplyInvoice("INV-1", [new SalesOrder.InvoicedLine(1, 6)]).ShouldBeFalse();
        order.ApplyInvoice("INV-2", [new SalesOrder.InvoicedLine(9, 1)]).ShouldBeFalse(); // no such line

        (order.Lines[0].InvoicedQuantity, order.Version, order.Status, order.Invoices.Count, order.IsInvoicing).ShouldBe((6m, version + 1, OrderStatus.Closed, 1, true));
    }

    [Fact]
    public void ACreditNoteTakesInvoicedQuantityBackAndAReturnReopensAnOrderClosedByDelivery()
    {
        var order = Approved(Line("PEN", 10, 5m));
        order.ApplyDelivery("ISS-1", [Out(1, "PEN", 10)]);
        order.Status.ShouldBe(OrderStatus.Closed);
        order.ApplyInvoice("INV-1", [new SalesOrder.InvoicedLine(1, 10)]);

        order.ApplyInvoice("CN-1", [new SalesOrder.InvoicedLine(1, -4)]).ShouldBeTrue();
        order.ApplyDelivery("RET-1", [Out(1, "PEN", -4)]).ShouldBeTrue(); // a customer return: negative quantities

        (order.Lines[0].InvoicedQuantity, order.Lines[0].DeliveredQuantity, order.Status).ShouldBe((6m, 6m, OrderStatus.Approved));
    }

    [Fact]
    public void AnApprovedOrderMayStillAddWhatIsNotInvoicedAndAClosedOneWhatWasDeliveredAndNotInvoiced()
    {
        var order = Approved(Line("PEN", 10, 5m), Line("INK", 4, 2m)); // 50 + 8
        order.Uninvoiced.ShouldBe(58m);

        order.ApplyInvoice("INV-1", [new SalesOrder.InvoicedLine(1, 4)]);
        order.Uninvoiced.ShouldBe(38m);

        order.ApplyDelivery("ISS-1", [Out(1, "PEN", 5)]);
        order.Close(); // 5 delivered, 4 invoiced: one pen (5) is still to invoice
        order.Uninvoiced.ShouldBe(5m);
    }

    [Fact]
    public void ADraftOrderAddsNothingYet() => Draft(Line("PEN", 10, 5m)).Uninvoiced.ShouldBe(0m);

    // ---- Delivery ----

    private static SalesOrder.DeliveredLine Out(int line, string item, decimal quantity) => new(line, item, quantity);

    [Fact]
    public void DeliveringEverythingClosesAnApprovedOrderAndTakingSomeBackReopensIt()
    {
        var order = Approved(Line("PEN", 10, 5m), Line("INK", 4, 2m));

        order.ApplyDelivery("ISS-1", [Out(1, "PEN", 10), Out(2, "INK", 2)]).ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.Approved); // ink is still owed
        order.ApplyDelivery("ISS-2", [Out(2, "INK", 2)]).ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.Closed);
        order.ClosedByDelivery.ShouldBeTrue();

        order.ApplyDelivery("REV-1", [Out(2, "INK", -1)]).ShouldBeTrue();
        (order.Status, order.ClosedByDelivery, order.Lines.Single(l => l.LineNumber == 2).DeliveredQuantity).ShouldBe((OrderStatus.Approved, false, 3m));
    }

    [Fact]
    public void AnOrderClosedByHandStaysClosed()
    {
        var order = Approved();
        order.ApplyDelivery("ISS-1", [Out(1, "PEN", 4)]);
        order.Close();

        order.ApplyDelivery("REV-1", [Out(1, "PEN", -4)]);

        (order.Status, order.ClosedByDelivery).ShouldBe((OrderStatus.Closed, false));
    }

    [Fact]
    public void TheSameDocumentCountsOnceAndEachDeliveryBumpsTheVersion()
    {
        var order = Approved();
        var version = order.Version;

        order.ApplyDelivery("ISS-1", [Out(1, "PEN", 3)]).ShouldBeTrue();
        order.ApplyDelivery("ISS-1", [Out(1, "PEN", 3)]).ShouldBeFalse();

        (order.Lines[0].DeliveredQuantity, order.Version, order.Deliveries.Count).ShouldBe((3m, version + 1, 1));
    }

    [Fact]
    public void AnOrderWithGoodsOutCannotBeCancelledButCanBeClosed()
    {
        var order = Approved();
        order.ApplyDelivery("ISS-1", [Out(1, "PEN", 3)]);

        Should.Throw<DomainException>(order.Cancel).Message.ShouldContain("goods delivered");
        order.Close();
        order.Status.ShouldBe(OrderStatus.Closed);
    }

    [Fact]
    public void ARevisionKeepsDeliveredLinesWithTheirItemAndNeverCutsThemBelowWhatWentOut()
    {
        var order = Approved(Line("PEN", 10, 5m), Line("INK", 4, 2m));
        order.ApplyDelivery("ISS-1", [Out(1, "PEN", 6)]);
        order.Revise();

        Should.Throw<DomainException>(() => order.Update("cus1", null, Day, null, null, null, [Line("INK", 4, 2m, 2)])).Message.ShouldContain("has goods delivered");
        Should.Throw<DomainException>(() => order.Update("cus1", null, Day, null, null, null, [Line("INK", 4, 2m, 1), Line("INK", 4, 2m, 2)])).Message.ShouldContain("keeps its item");
        Should.Throw<DomainException>(() => order.Update("cus1", null, Day, null, null, null, [Line("PEN", 5, 5m, 1), Line("INK", 4, 2m, 2)])).Message.ShouldContain("6 are delivered");
        order.Update("cus1", null, Day, null, null, null, [Line("PEN", 8, 5m, 1), Line("INK", 4, 2m, 2)]);
        order.Lines.Single(l => l.LineNumber == 1).Quantity.ShouldBe(8m);
    }

    [Fact]
    public void WhileRevisedADeliveryStillCountsAndRaisesAQuantityThatWasCutBelowIt()
    {
        var order = Approved(Line("PEN", 10, 5m));
        order.Revise();
        order.Update("cus1", null, Day, null, null, null, [Line("PEN", 3, 5m, 1)]);

        order.ApplyDelivery("ISS-1", [Out(1, "PEN", 5)]).ShouldBeTrue();

        (order.Status, order.Lines[0].Quantity, order.Lines[0].DeliveredQuantity).ShouldBe((OrderStatus.Draft, 5m, 5m));
    }

    [Fact]
    public void AnOrderThatWasNeverApprovedStillRecordsTheDocumentButDoesNotClose()
    {
        var order = Draft();

        order.ApplyDelivery("ISS-1", [Out(1, "PEN", 10)]).ShouldBeTrue();

        order.Status.ShouldBe(OrderStatus.Draft);
    }

}

/// <summary>Price lists: which price applies, and how lines are priced from them.</summary>
public sealed class PriceListRules
{
    private static readonly DateOnly Day = new(2027, 3, 15);

    private static PriceLineInput P(string item, decimal price, decimal min, DateOnly? from, DateOnly? to) => new(item, price, min, from, to);

    private static PriceList List(params PriceLineInput[] lines) => PriceList.Create("hq", "retail", "Retail", null, "EGP", false, lines);

    [Fact]
    public void TheBestQuantityBreakAppliesAndOnlyWithinItsDates()
    {
        var list = List(
            P("PEN", 5m, 0m, null, null),
            P("PEN", 4m, 100m, null, null),
            P("PEN", 3m, 10m, new DateOnly(2027, 4, 1), null),
            P("INK", 9m, 0m, null, new DateOnly(2027, 3, 31)));

        list.PriceFor("PEN", 1, Day).ShouldBe(5m);
        list.PriceFor("PEN", 100, Day).ShouldBe(4m);
        list.PriceFor("PEN", 10, Day).ShouldBe(5m); // the 10-piece price starts in April
        list.PriceFor("PEN", 10, new DateOnly(2027, 4, 1)).ShouldBe(3m);
        list.PriceFor("INK", 1, Day).ShouldBe(9m);
        list.PriceFor("INK", 1, new DateOnly(2027, 4, 1)).ShouldBeNull();
        list.PriceFor("CAP", 1, Day).ShouldBeNull();
    }

    [Fact]
    public void ABadPriceLineIsRefused()
    {
        Should.Throw<DomainException>(() => List(P("PEN", -1m, 0m, null, null))).Message.ShouldContain("not negative");
        Should.Throw<DomainException>(() => List(P("PEN", 1m, 0m, Day, Day.AddDays(-1)))).Message.ShouldContain("ends before it starts");
        Should.Throw<DomainException>(() => List(P("PEN", 1m, 0m, null, null), P("PEN", 2m, 0m, null, null))).Message.ShouldContain("two prices");
        Should.Throw<DomainException>(() => PriceList.Create("hq", "x", "X", null, "EGP", true, []).Update("X", null, false, true, [])).Message.ShouldContain("default price list is active");
    }

    [Fact]
    public void PricingTakesTheListsPriceWhenNoneIsTypedAndRefusesAnItemWithNone()
    {
        var list = List(P("PEN", 5m, 0m, null, null));

        var priced = PriceBook.Price([new SalesLineInput(null, "pen", null, 2), new SalesLineInput(null, "PEN", null, 2, 4m, "friend")], list, Day);

        priced.IsSuccess.ShouldBeTrue();
        priced.Value.Select(l => (l.UnitPrice, l.ListPrice, l.OverrideReason)).ShouldBe([(5m, (decimal?)5m, (string?)null), (4m, (decimal?)5m, "friend")]);
        PriceBook.Price([new SalesLineInput(null, "CAP", null, 1)], list, Day).IsSuccess.ShouldBeFalse();
        PriceBook.Price([new SalesLineInput(null, "CAP", null, 1, 2m)], null, Day).Value[0].ListPrice.ShouldBeNull();
    }
}

/// <summary>Quotations: sending, accepting, converting, and the validity date.</summary>
public sealed class QuotationRules
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Day = new(2027, 3, 1);

    private static PricedLine Line(decimal quantity = 2, decimal price = 5m) => new(null, "PEN", null, quantity, price, price, null);

    private static Quotation Draft(DateOnly? validUntil = null) =>
        Quotation.Create("hq", "cus1", "EGP", null, Day, validUntil ?? Day.AddDays(30), null, null, [Line(), Line(1, 3m)], "mona", Now);

    [Fact]
    public void ADraftKnowsItsTotalAndIsNumberedWhenSent()
    {
        var q = Draft();
        (q.Status, q.Number, q.Total, q.NeedsNumber).ShouldBe((QuotationStatus.Draft, (string?)null, 13m, true));
        Should.Throw<InvalidOperationException>(() => q.Send(null, Day));

        q.Send("QT-2027-000001", Day);

        (q.Status, q.Number).ShouldBe((QuotationStatus.Sent, "QT-2027-000001"));
        q.Reopen();
        q.Send(null, Day);
        q.Number.ShouldBe("QT-2027-000001");
    }

    [Fact]
    public void ItIsValidUntilItsDateAndNotBeforeItsOwnDate()
    {
        Should.Throw<DomainException>(() => Draft(Day.AddDays(-1))).Message.ShouldContain("not valid until before its date");
        var q = Draft(Day.AddDays(5));
        q.Send("QT-1", Day);

        q.IsExpired(Day.AddDays(5)).ShouldBeFalse();
        q.IsExpired(Day.AddDays(6)).ShouldBeTrue();
        Should.Throw<DomainException>(() => q.Accept(Day.AddDays(6))).Message.ShouldContain("valid until");
        Should.Throw<DomainException>(() => q.Convert(Day.AddDays(6), 1)).Message.ShouldContain("valid until");
        Should.Throw<DomainException>(() => Draft(Day.AddDays(5)).Send("QT-2", Day.AddDays(6))).Message.ShouldContain("has passed");
    }

    [Fact]
    public void AcceptedOrSentQuotationsAreMadeIntoAnOrderOnce()
    {
        var q = Draft();
        q.Send("QT-1", Day);
        q.Accept(Day);
        q.Convert(Day, 7);

        (q.Status, q.OrderId).ShouldBe((QuotationStatus.Converted, (int?)7));
        Should.Throw<DomainException>(() => q.Convert(Day, 8)).Message.ShouldContain("cannot be made into an order");
        Should.Throw<DomainException>(() => q.Decline()).Message.ShouldContain("cannot be declined");
    }

    [Fact]
    public void ADraftIsNotAcceptedAndADeclinedOneIsNotConverted()
    {
        var q = Draft();
        Should.Throw<DomainException>(() => q.Accept(Day)).Message.ShouldContain("cannot be accepted");
        q.Send("QT-1", Day);
        q.Decline();
        Should.Throw<DomainException>(() => q.Convert(Day, 1)).Message.ShouldContain("cannot be made into an order");
        Should.Throw<DomainException>(() => q.Update("c", null, Day, Day, null, null, [Line()])).Message.ShouldContain("cannot be changed");
    }
}
