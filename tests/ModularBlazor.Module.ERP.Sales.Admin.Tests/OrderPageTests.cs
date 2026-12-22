using soft.square.net.ModularBlazor.Abstractions.MudTail;
using ModularBlazor.Module.ERP.Sales.Admin.Pages;

namespace ModularBlazor.Module.ERP.Sales.Admin.Tests;

public sealed class OrderPageTests : SalesTestContext
{
    [Fact]
    public void ListsTheOrdersAndANeverSubmittedDraftShowsAsADraft()
    {
        var page = Render<SalesOrders>();

        page.WaitForAssertion(() => page.Find("tr[data-order-row='5']"));
        page.Find("tr[data-order-row='5']").TextContent.ShouldContain("Draft");
        page.Find("tr[data-order-row='6']").TextContent.ShouldContain("SO-2027-000001");
        page.Find("tr[data-order-row='6']").TextContent.ShouldContain("120.50");
        page.FindAll("[role=alert]").ShouldBeEmpty();
    }

    [Fact]
    public void ADraftIsWrittenInTheGridAndCanBeSubmittedOrRemovedButNotApproved()
    {
        var page = Render<SalesOrders>();
        page.WaitForAssertion(() => page.Find("tr[data-order-row='5'] .iv-open-order"));

        page.Find("tr[data-order-row='5'] .iv-open-order").Click();

        page.WaitForAssertion(() => page.Find("#iv-submit"));
        page.Find("#iv-save");
        page.Find("#iv-delete");
        page.FindAll("#iv-approve").ShouldBeEmpty();
        page.FindComponent<MudTailLinesGrid>().Instance.Columns.Select(c => c.Key).ShouldBe(["item", "description", "quantity", "price", "reason"]);
    }

    [Fact]
    public void ASubmittedOrderIsReadOnlyAndIsApprovedByPressingTwice()
    {
        var page = Render<SalesOrders>();
        page.WaitForAssertion(() => page.Find("tr[data-order-row='6'] .iv-open-order"));
        page.Find("tr[data-order-row='6'] .iv-open-order").Click();

        page.WaitForAssertion(() => page.Find("#iv-approve"));
        page.FindAll("#iv-save").ShouldBeEmpty();
        page.Find("#iv-return");
        page.FindComponent<MudTailLinesGrid>().Instance.Columns.Select(c => c.Key).ShouldContain("listPrice");
        page.FindComponent<MudTailLinesGrid>().Instance.Columns.Select(c => c.Key).ShouldNotContain("received");

        page.Find("#iv-approve").Click();
        Api.Calls.ShouldNotContain(("POST", "/api/erp-sales/orders/HQ/6/approve"));
        page.Find("#iv-approve").TextContent.ShouldContain("Press again");
        page.Find("#iv-approve").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-sales/orders/HQ/6/approve")));
        page.WaitForAssertion(() => page.Find("#iv-order-status").TextContent.ShouldContain("Approved"));
        page.FindAll("#iv-approve").ShouldBeEmpty();
        page.Find("#iv-revise");
    }

    [Fact]
    public void SpeaksArabic()
    {
        InCulture("ar", () =>
        {
            var page = Render<SalesOrders>();

            page.WaitForAssertion(() => page.Find("#iv-new-order"));
            page.Find("#iv-new-order").TextContent.ShouldContain("أمر بيع جديد");
        });
    }
}

public sealed class QuotationPageTests : SalesTestContext
{
    [Fact]
    public void ADraftIsWrittenInTheGridAndASentOneIsAcceptedOrMadeIntoAnOrder()
    {
        var page = Render<Quotations>();
        page.WaitForAssertion(() => page.Find("tr[data-quotation-row='7'] .iv-open-quotation"));
        page.Find("tr[data-quotation-row='8']").TextContent.ShouldContain("QT-2027-000001");

        page.Find("tr[data-quotation-row='7'] .iv-open-quotation").Click();
        page.WaitForAssertion(() => page.Find("#iv-send"));
        page.FindAll("#iv-accept").ShouldBeEmpty();
        page.FindAll("#iv-convert").ShouldBeEmpty();

        page.Find("#iv-close").Click();
        page.Find("tr[data-quotation-row='8'] .iv-open-quotation").Click();
        page.WaitForAssertion(() => page.Find("#iv-accept"));
        page.Find("#iv-convert");
        page.FindAll("#iv-save").ShouldBeEmpty();

        page.Find("#iv-accept").Click();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-sales/quotations/HQ/8/accept")));
        page.WaitForAssertion(() => page.Find("#iv-quotation-status").TextContent.ShouldContain("Accepted"));
    }
}

public sealed class PriceListPageTests : SalesTestContext
{
    [Fact]
    public void ShowsTheListsTheirLinesAndTheCustomersAssignments()
    {
        var page = Render<PriceLists>();

        page.WaitForAssertion(() => page.Find("tr[data-list-row='RETAIL']"));
        page.Find("tr[data-list-row='RETAIL']").TextContent.ShouldContain("Default");
        page.Find("tr[data-customer-row='CUS1']").TextContent.ShouldContain("RETAIL");

        page.Find("tr[data-list-row='RETAIL'] .iv-open-list").Click();
        page.WaitForAssertion(() => page.Find("[data-list='RETAIL']"));
        page.FindComponent<MudTailLinesGrid>().Instance.Columns.Select(c => c.Key).ShouldBe(["item", "price", "min", "from", "to"]);
        page.FindAll("[role=alert]").ShouldBeEmpty();
    }
}

public sealed class SettingsPageTests : SalesTestContext
{
    [Fact]
    public void ShowsTheSettingsAndTheLimits()
    {
        var page = Render<SalesSettings>();

        page.WaitForAssertion(() => page.Find("tr[data-limit-row='sara']"));
        page.Find("tr[data-limit-row='sara']").TextContent.ShouldContain("500.00");
        page.FindAll("#iv-tolerance").ShouldBeEmpty();
        page.Find("#iv-default-limit").GetAttribute("value").ShouldBe("1000");
    }
}
