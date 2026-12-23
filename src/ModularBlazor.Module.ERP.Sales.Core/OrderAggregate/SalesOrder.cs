namespace ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<OrderStatus>))]
public enum OrderStatus
{
    /// <summary>Being written. A revision of an approved order is a draft again.</summary>
    Draft = 1,

    /// <summary>Waiting for someone to approve it.</summary>
    Submitted = 2,

    /// <summary>Approved: the customer is promised these goods. Delivery and invoicing come with later slices.</summary>
    Approved = 3,

    /// <summary>Finished: nothing more will be delivered or invoiced on it.</summary>
    Closed = 4,

    /// <summary>Dropped before it was approved or while nothing was delivered. The number stays used.</summary>
    Cancelled = 5
}

/// <summary>
/// A line with its price settled: <paramref name="ListPrice"/> is what the price list says (null: it has no price for the item),
/// <paramref name="UnitPrice"/> is what the customer pays. A price that is not the list's carries a reason.
/// </summary>
/// <param name="LineNumber">The line of the document it changes; left out, a new line.</param>
public sealed record PricedLine(int? LineNumber, string? Item, string? Description, decimal Quantity, decimal UnitPrice, decimal? ListPrice, string? OverrideReason);

/// <summary>The checks a quotation line and an order line share.</summary>
public static class LineRules
{
    public const int DescriptionMaxLength = 200;
    public const int ReasonMaxLength = 200;
    public const decimal MaxQuantity = Rules.MaxAmount;

    /// <summary>The checked line: item code, description, reason and the price at six decimals.</summary>
    public static (string Item, string? Description, decimal UnitPrice, string? Reason) Check(PricedLine line)
    {
        var item = Rules.Code(line.Item, 30);
        var description = Rules.Text(line.Description, DescriptionMaxLength, "description");
        if (line.Quantity <= 0 || line.Quantity > MaxQuantity || decimal.Round(line.Quantity, 4) != line.Quantity)
            throw new DomainException($"{item}: the quantity is more than zero, with at most 4 decimals.");
        if (line.UnitPrice < 0 || line.UnitPrice > Rules.MaxAmount || decimal.Round(line.UnitPrice, 6) != line.UnitPrice)
            throw new DomainException($"{item}: the price is not negative, with at most 6 decimals.");
        if (Rules.Money(line.Quantity * line.UnitPrice) > Rules.MaxAmount) throw new DomainException($"{item}: the line total is too large.");
        var reason = Rules.Text(line.OverrideReason, ReasonMaxLength, "reason");
        if (line.ListPrice is { } list && Rules.Cost(list) != Rules.Cost(line.UnitPrice) && reason is null)
            throw new DomainException($"{item}: the price differs from the price list ({list:0.######}), so say why.");
        return (item, description, Rules.Cost(line.UnitPrice), Rules.Cost(line.UnitPrice) == (line.ListPrice is null ? null : Rules.Cost(line.ListPrice.Value)) ? null : reason);
    }
}

public sealed class SalesOrderLine
{
    private SalesOrderLine() { } // EF Core

    internal SalesOrderLine(int number, string item, string? description, decimal quantity, decimal unitPrice, decimal? listPrice, string? reason) =>
        (LineNumber, ItemCode, Description, Quantity, UnitPrice, ListPrice, OverrideReason) = (number, item, description, quantity, unitPrice, listPrice, reason);

    public int Id { get; private set; }
    public int LineNumber { get; private set; }
    public string ItemCode { get; private set; } = "";
    public string? Description { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }

    /// <summary>What the price list said when the line was written; null: it had no price.</summary>
    public decimal? ListPrice { get; private set; }

    /// <summary>Why the price is not the list's.</summary>
    public string? OverrideReason { get; private set; }

    /// <summary>What Inventory has delivered on this line (a delivery adds, its reversal takes back).</summary>
    public decimal DeliveredQuantity { get; private set; }

    /// <summary>What Finance has invoiced on this line (posted invoices; never more than was delivered).</summary>
    public decimal InvoicedQuantity { get; private set; }

    public decimal Total => Rules.Money(Quantity * UnitPrice);

    /// <summary>What is still to deliver; never below zero.</summary>
    public decimal Remaining => Math.Max(Quantity - DeliveredQuantity, 0m);

    internal void Change(string? description, decimal quantity, decimal unitPrice, decimal? listPrice, string? reason) =>
        (Description, Quantity, UnitPrice, ListPrice, OverrideReason) = (description, quantity, unitPrice, listPrice, reason);

    internal void RaiseQuantity(decimal quantity) => Quantity = quantity;

    internal void Deliver(decimal quantity) => DeliveredQuantity = Math.Max(DeliveredQuantity + quantity, 0m);

    internal void Invoice(decimal quantity) => InvoicedQuantity = Math.Max(InvoicedQuantity + quantity, 0m);
}

/// <summary>One posted invoice's quantity on one line of an order.</summary>
public sealed class OrderInvoice
{
    private OrderInvoice() { } // EF Core

    internal OrderInvoice(string invoiceNumber, int lineNumber, decimal quantity) => (InvoiceNumber, LineNumber, Quantity) = (invoiceNumber, lineNumber, quantity);

    public int Id { get; private set; }
    public string InvoiceNumber { get; private set; } = "";
    public int LineNumber { get; private set; }
    public decimal Quantity { get; private set; }
}

/// <summary>One delivery document's quantity on one line of an order.</summary>
public sealed class OrderDelivery
{
    private OrderDelivery() { } // EF Core

    internal OrderDelivery(string documentNumber, int lineNumber, decimal quantity) => (DocumentNumber, LineNumber, Quantity) = (documentNumber, lineNumber, quantity);

    public int Id { get; private set; }
    public string DocumentNumber { get; private set; } = "";
    public int LineNumber { get; private set; }
    public decimal Quantity { get; private set; }
}

/// <summary>
/// A sales order to a customer. It is numbered when first submitted (so a draft that is dropped uses no number), then
/// approved by someone whose limit covers its total. An approved order is changed by revising it: that reopens it as a
/// draft, to be approved again.
/// </summary>
public sealed class SalesOrder : AggregateRoot<int>, ITenantOwned
{
    public const int MaxLines = 200;
    public const int NumberMaxLength = 30;
    public const int ReferenceMaxLength = 100;
    public const int TextMaxLength = 500;
    public const int UserMaxLength = 100;
    private const int PartyCodeMaxLength = 30;

    private readonly List<SalesOrderLine> _lines = [];
    private readonly List<OrderDelivery> _deliveries = [];
    private readonly List<OrderInvoice> _invoices = [];

    private SalesOrder() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";

    /// <summary>Null while it is a draft that was never submitted.</summary>
    public string? Number { get; private set; }

    public string CustomerCode { get; private set; } = "";

    /// <summary>The company's currency: an order is in it.</summary>
    public string Currency { get; private set; } = "";

    /// <summary>The price list the prices came from, if any.</summary>
    public string? PriceListCode { get; private set; }

    /// <summary>The quotation this order was made from.</summary>
    public string? QuotationNumber { get; private set; }

    public OrderStatus Status { get; private set; }
    public DateOnly OrderDate { get; private set; }
    public DateOnly? PromisedDate { get; private set; }
    public string? Reference { get; private set; }
    public string? Notes { get; private set; }

    /// <summary>0 for the order as first approved; each revision adds one.</summary>
    public int Revision { get; private set; }

    /// <summary>Why the approver sent it back (cleared when it is submitted again).</summary>
    public string? ReturnReason { get; private set; }

    /// <summary>True when the order closed itself because everything was delivered (a reversed delivery then reopens it).</summary>
    public bool ClosedByDelivery { get; private set; }

    public string CreatedBy { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
    public string? ApprovedBy { get; private set; }
    public DateTimeOffset? ApprovedAt { get; private set; }
    public int Version { get; private set; }

    public IReadOnlyList<SalesOrderLine> Lines => _lines;

    /// <summary>The delivery documents recorded, so a message that arrives twice counts once.</summary>
    public IReadOnlyList<OrderDelivery> Deliveries => _deliveries;
    public IReadOnlyList<OrderInvoice> Invoices => _invoices;

    public decimal Total => Rules.Money(_lines.Sum(l => l.Total));

    public static SalesOrder Create(
        string companyCode, string customerCode, string currency, string? priceListCode, string? quotationNumber, DateOnly orderDate, DateOnly? promisedDate,
        string? reference, string? notes, IReadOnlyList<PricedLine> lines, string createdBy, DateTimeOffset now)
    {
        var order = new SalesOrder
        {
            CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength),
            Currency = currency,
            QuotationNumber = quotationNumber,
            Status = OrderStatus.Draft,
            CreatedBy = Rules.Text(createdBy, UserMaxLength, "user") ?? throw new DomainException("A user is needed."),
            CreatedAt = now
        };
        order.SetHeader(customerCode, priceListCode, orderDate, promisedDate, reference, notes);
        order.SetLines(lines);
        return order;
    }

    /// <summary>Changes a draft: the header and the lines (the whole list; see <see cref="SetLines"/>).</summary>
    public void Update(string customerCode, string? priceListCode, DateOnly orderDate, DateOnly? promisedDate, string? reference, string? notes, IReadOnlyList<PricedLine> lines)
    {
        RequireStatus("changed", OrderStatus.Draft);
        SetHeader(customerCode, priceListCode, orderDate, promisedDate, reference, notes);
        SetLines(lines);
        Version++;
    }

    public void Submit(string? numberIfNew)
    {
        RequireStatus("submitted", OrderStatus.Draft);
        if (_lines.Count == 0) throw new DomainException("An order needs at least one line.");
        if (Number is null)
            Number = numberIfNew ?? throw new InvalidOperationException("A first submission takes a number.");
        ReturnReason = null;
        Status = OrderStatus.Submitted;
        Version++;
    }

    public bool NeedsNumber => Number is null;

    /// <param name="limit">What the approver may approve (the order's total); null: any.</param>
    public void Approve(string user, decimal? limit, DateTimeOffset now)
    {
        RequireStatus("approved", OrderStatus.Submitted);
        var total = Total;
        if (limit is not null && total > limit)
            throw new DomainException($"{Number} is {total:0.####}, above your approval limit of {limit:0.####}; someone with a higher limit approves it.");
        (ApprovedBy, ApprovedAt) = (Rules.Text(user, UserMaxLength, "user"), now);
        Status = OrderStatus.Approved;
        Version++;
    }

    /// <summary>The approver sends a submitted order back to its writer.</summary>
    public void Return(string? reason)
    {
        RequireStatus("sent back", OrderStatus.Submitted);
        ReturnReason = Rules.Text(reason, TextMaxLength, "reason");
        Status = OrderStatus.Draft;
        Version++;
    }

    /// <summary>Reopens an approved order as a draft, to be changed and approved again.</summary>
    public void Revise()
    {
        RequireStatus("revised", OrderStatus.Approved);
        Revision++;
        (ApprovedBy, ApprovedAt, ReturnReason) = (null, null, null);
        Status = OrderStatus.Draft;
        Version++;
    }

    public void Cancel()
    {
        RequireStatus("cancelled", OrderStatus.Draft, OrderStatus.Submitted, OrderStatus.Approved);
        if (IsDelivering) throw new DomainException($"{Number} has goods delivered, so it cannot be cancelled; close it instead.");
        Status = OrderStatus.Cancelled;
        Version++;
    }

    /// <summary>Finishes an order.</summary>
    public void Close()
    {
        RequireStatus("closed", OrderStatus.Approved);
        Status = OrderStatus.Closed;
        ClosedByDelivery = false;
        Version++;
    }

    /// <summary>Some goods have gone out.</summary>
    public bool IsDelivering => _lines.Any(l => l.DeliveredQuantity > 0);

    /// <summary>Everything ordered has gone out.</summary>
    public bool IsFullyDelivered => _lines.Count > 0 && _lines.All(l => l.DeliveredQuantity >= l.Quantity);

    public sealed record DeliveredLine(int LineNumber, string ItemCode, decimal Quantity);

    /// <summary>
    /// Inventory delivered (or, negative quantities, took back) goods against this order. Inventory checked the order before it posted, so
    /// this never refuses: the goods are gone. The same document is recorded once. The order follows: delivering the last of it closes an
    /// approved order, and taking some back reopens one that closed that way. While the order is being revised, Inventory delivers against
    /// the last approved version, so a line the revision dropped comes back and a quantity cut below what was delivered is raised to it.
    /// </summary>
    /// <returns>False when this document was recorded already.</returns>
    public bool ApplyDelivery(string documentNumber, IReadOnlyList<DeliveredLine> delivered)
    {
        if (_deliveries.Any(d => d.DocumentNumber == documentNumber)) return false;
        var revising = Revision > 0 && Status is OrderStatus.Draft or OrderStatus.Submitted;
        foreach (var d in delivered)
        {
            var line = _lines.FirstOrDefault(l => l.LineNumber == d.LineNumber);
            if (line is null)
            {
                line = new SalesOrderLine(d.LineNumber, d.ItemCode, null, Math.Max(d.Quantity, 0), 0m, null, null);
                _lines.Add(line);
            }
            line.Deliver(d.Quantity);
            if (revising && line.DeliveredQuantity > line.Quantity) line.RaiseQuantity(line.DeliveredQuantity);
            _deliveries.Add(new OrderDelivery(documentNumber, d.LineNumber, d.Quantity));
        }
        if (Status == OrderStatus.Approved && IsFullyDelivered) (Status, ClosedByDelivery) = (OrderStatus.Closed, true);
        else if (Status == OrderStatus.Closed && ClosedByDelivery && !IsFullyDelivered) (Status, ClosedByDelivery) = (OrderStatus.Approved, false);
        Version++;
        return true;
    }

    /// <summary>
    /// What this order may still add to what the customer owes: an approved order, everything not yet invoiced; a closed one, what
    /// was delivered and not yet invoiced; any other, nothing (it is not a commitment yet). Counted against the credit limit.
    /// </summary>
    public decimal Uninvoiced => Status switch
    {
        OrderStatus.Approved => Rules.Money(_lines.Sum(l => Math.Max(l.Quantity - l.InvoicedQuantity, 0m) * l.UnitPrice)),
        OrderStatus.Closed => Rules.Money(_lines.Sum(l => Math.Max(l.DeliveredQuantity - l.InvoicedQuantity, 0m) * l.UnitPrice)),
        _ => 0m
    };

    /// <summary>The same, for an order that is being approved now: everything not yet invoiced.</summary>
    public decimal ToCommit => Rules.Money(_lines.Sum(l => Math.Max(l.Quantity - l.InvoicedQuantity, 0m) * l.UnitPrice));

    /// <summary>Some goods have been invoiced.</summary>
    public bool IsInvoicing => _lines.Any(l => l.InvoicedQuantity > 0);

    public sealed record InvoicedLine(int LineNumber, decimal Quantity);

    /// <summary>
    /// Finance posted an invoice for delivered goods of this order. Finance checked the quantities against what was delivered, so this
    /// never refuses. The same invoice is recorded once; the status does not move (it follows the goods).
    /// </summary>
    /// <returns>False when this invoice was recorded already, or names no line of the order.</returns>
    public bool ApplyInvoice(string invoiceNumber, IReadOnlyList<InvoicedLine> invoiced)
    {
        if (_invoices.Any(i => i.InvoiceNumber == invoiceNumber)) return false;
        var any = false;
        foreach (var i in invoiced)
        {
            if (_lines.FirstOrDefault(l => l.LineNumber == i.LineNumber) is not { } line) continue;
            line.Invoice(i.Quantity);
            _invoices.Add(new OrderInvoice(invoiceNumber, i.LineNumber, i.Quantity));
            any = true;
        }
        if (any) Version++;
        return any;
    }

    private void RequireStatus(string what, params OrderStatus[] allowed)
    {
        if (!allowed.Contains(Status))
            throw new DomainException($"{Number ?? "The order"} is {Status.ToString().ToLowerInvariant()}, so it cannot be {what}.");
    }

    private void SetHeader(string customerCode, string? priceListCode, DateOnly orderDate, DateOnly? promisedDate, string? reference, string? notes)
    {
        if (promisedDate is not null && promisedDate < orderDate) throw new DomainException("The promised date is not before the order date.");
        CustomerCode = Rules.Code(customerCode, PartyCodeMaxLength);
        PriceListCode = string.IsNullOrWhiteSpace(priceListCode) ? null : Rules.Code(priceListCode);
        OrderDate = orderDate;
        PromisedDate = promisedDate;
        Reference = Rules.Text(reference, ReferenceMaxLength, "reference");
        Notes = Rules.Text(notes, TextMaxLength, "notes");
    }

    /// <summary>
    /// Replaces the lines with the typed ones. A typed line that names a line of the order changes it; one that does not is new;
    /// a line of the order that is not typed is taken out.
    /// </summary>
    private void SetLines(IReadOnlyList<PricedLine> inputs)
    {
        if (inputs.Count > MaxLines) throw new DomainException($"An order has at most {MaxLines} lines.");
        var keep = new HashSet<int>();
        foreach (var delivered in _lines.Where(l => l.DeliveredQuantity > 0))
            if (!inputs.Any(i => i.LineNumber == delivered.LineNumber && i.Item is { } item && item.Trim().ToUpperInvariant() == delivered.ItemCode))
                throw new DomainException($"Line {delivered.LineNumber} has goods delivered, so it stays and keeps its item.");
        var next = _lines.Count == 0 ? 1 : _lines.Max(l => l.LineNumber) + 1;
        var added = new List<SalesOrderLine>();
        foreach (var input in inputs)
        {
            var (item, description, price, reason) = LineRules.Check(input);
            if (input.LineNumber is { } number)
            {
                var line = _lines.FirstOrDefault(l => l.LineNumber == number) ?? throw new DomainException($"{Number ?? "The order"} has no line {number}.");
                if (!keep.Add(number)) throw new DomainException($"Line {number} is on the order twice.");
                if (line.ItemCode != item) { added.Add(new SalesOrderLine(number, item, description, input.Quantity, price, input.ListPrice, reason)); keep.Remove(number); }
                else if (input.Quantity < line.DeliveredQuantity) throw new DomainException($"Line {number}: {line.DeliveredQuantity:0.####} are delivered, so the quantity is not less.");
                else line.Change(description, input.Quantity, price, input.ListPrice, reason);
            }
            else
                added.Add(new SalesOrderLine(next++, item, description, input.Quantity, price, input.ListPrice, reason));
        }

        var replaced = added.Select(a => a.LineNumber).ToHashSet();
        _lines.RemoveAll(l => !keep.Contains(l.LineNumber) || replaced.Contains(l.LineNumber));
        _lines.AddRange(added);
    }
}

/// <summary>The numbers of sales documents in one year, per company and kind. It only moves inside the transaction that saves the numbered document, so there are no gaps.</summary>
public sealed class SalesCounter : AggregateRoot<int>, ITenantOwned
{
    private SalesCounter() { } // EF Core

    public SalesCounter(string companyCode, string documentType, int year) => (CompanyCode, DocumentType, Year) = (companyCode, documentType, year);

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string DocumentType { get; private set; } = "";
    public int Year { get; private set; }
    public int LastNumber { get; private set; }

    public static string Format(string prefix, int year, int number) => $"{prefix}-{year}-{number:000000}";
}

public static class SalesDocumentTypes
{
    public const string Order = "order";
    public const string Quotation = "quotation";

    public static string Prefix(string documentType) => documentType switch
    {
        Order => "SO",
        Quotation => "QT",
        _ => throw new DomainException("Unknown kind of sales document.")
    };
}

public sealed class SalesOrderSpec : SingleResultSpecification<SalesOrder>
{
    public SalesOrderSpec(string companyCode, int id) => Query.Where(o => o.CompanyCode == companyCode && o.Id == id);
}

public sealed class SalesOrderByNumberSpec : SingleResultSpecification<SalesOrder>
{
    public SalesOrderByNumberSpec(string companyCode, string number) => Query.Where(o => o.CompanyCode == companyCode && o.Number == number);
}

/// <summary>The customer's approved and closed orders other than <paramref name="exceptId"/>, untracked: what they may still owe for.</summary>
public sealed class CommittedOrdersSpec : Specification<SalesOrder>
{
    public CommittedOrdersSpec(string companyCode, string customerCode, int exceptId) =>
        Query.Where(o => o.CompanyCode == companyCode && o.CustomerCode == customerCode && o.Id != exceptId
                         && (o.Status == OrderStatus.Approved || o.Status == OrderStatus.Closed))
            .AsNoTracking();
}

public sealed class SalesOrderPageSpec : Specification<SalesOrder>
{
    public SalesOrderPageSpec(string companyCode, OrderStatus? status, string? customer, int skip, int take) =>
        Query.Where(o => o.CompanyCode == companyCode && (status == null || o.Status == status) && (customer == null || o.CustomerCode == customer))
            .OrderByDescending(o => o.OrderDate).ThenByDescending(o => o.Id).Skip(skip).Take(take).AsNoTracking();
}

/// <summary>A company's orders that have a number (the ones other modules were told about) with an id above <paramref name="afterId"/>, oldest first: a page of a replay.</summary>
public sealed class NumberedOrdersAfterSpec : Specification<SalesOrder>
{
    public NumberedOrdersAfterSpec(string companyCode, int afterId, int take) =>
        Query.Where(o => o.CompanyCode == companyCode && o.Number != null && o.Id > afterId).OrderBy(o => o.Id).Take(take).AsNoTracking();
}

public sealed class SalesOrderCountSpec : Specification<SalesOrder>
{
    public SalesOrderCountSpec(string companyCode, OrderStatus? status, string? customer) =>
        Query.Where(o => o.CompanyCode == companyCode && (status == null || o.Status == status) && (customer == null || o.CustomerCode == customer));
}
