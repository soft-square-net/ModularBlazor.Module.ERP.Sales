using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Sales.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;

namespace ModularBlazor.Module.ERP.Sales.UseCases.Orders;

/// <param name="Orders">How many <c>erp-sales.order-changed.v1</c> events were sent again (one per order that has a number, drafts included once they were submitted).</param>
/// <param name="Next">Send it as <c>after</c> to continue: there may be more orders. Null: the company's last order was reached.</param>
public sealed record ReplayEventsResult(int Orders, int? Next);

/// <summary>
/// Sends the events of a company's existing orders again, built from the orders as they are now by the same code that builds them
/// when an order changes. Past events cannot be read back (the outbox is emptied a week after sending), and a module that
/// subscribed late (Reporting) has never seen them. Receivers take a newer version only, so an order they hold at this version
/// changes nothing, and one they never heard of is added. It goes by page: <paramref name="After"/> is the last order id of the
/// previous page and <paramref name="Take"/> the page size.
/// </summary>
public sealed record ReplayEventsCommand(string Company, int After = 0, int Take = ReplayEventsHandler.DefaultTake) : ICommand<Result<ReplayEventsResult>>;

public sealed class ReplayEventsHandler(IRepository<SalesOrder> orders, IReadRepository<CompanyCopy> companies, IIntegrationEvents events)
    : ICommandHandler<ReplayEventsCommand, Result<ReplayEventsResult>>
{
    public const int DefaultTake = 1000;
    public const int MaxTake = 5000;

    /// <summary>Orders read, published and saved together (the saves keep the change tracker and the outbox batches small).</summary>
    private const int Batch = 200;

    public async ValueTask<Result<ReplayEventsResult>> Handle(ReplayEventsCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        if (await companies.FirstOrDefaultAsync(new CompanyByCodeSpec(company), ct) is null)
            return Result<ReplayEventsResult>.NotFound($"There is no company {company}.");

        var left = Math.Clamp(command.Take, 1, MaxTake);
        var after = Math.Max(command.After, 0);
        var sent = 0;
        var more = false;

        while (left > 0)
        {
            var take = Math.Min(Batch, left);
            var page = await orders.ListAsync(new NumberedOrdersAfterSpec(company, after, take), ct);
            if (page.Count == 0) break;

            foreach (var order in page) OrderEvents.Publish(events, order);
            sent += page.Count;
            await orders.SaveChangesAsync(ct); // the outbox rows are written by this save: nothing else changes

            after = page[^1].Id;
            left -= page.Count;
            more = page.Count == take;
            if (!more) break;
        }

        return new ReplayEventsResult(sent, more ? after : null);
    }
}
