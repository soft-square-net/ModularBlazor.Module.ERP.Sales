using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;

namespace ModularBlazor.Module.ERP.Sales.Core.QuotationAggregate;

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<QuotationStatus>))]
public enum QuotationStatus
{
    /// <summary>Being written; no number yet.</summary>
    Draft = 1,

    /// <summary>Numbered and offered to the customer.</summary>
    Sent = 2,

    /// <summary>The customer said yes.</summary>
    Accepted = 3,

    /// <summary>The customer said no.</summary>
    Declined = 4,

    /// <summary>Made into a sales order.</summary>
    Converted = 5
}

public sealed class QuotationLine
{
    private QuotationLine() { } // EF Core

    internal QuotationLine(int number, string item, string? description, decimal quantity, decimal unitPrice, decimal? listPrice, string? reason) =>
        (LineNumber, ItemCode, Description, Quantity, UnitPrice, ListPrice, OverrideReason) = (number, item, description, quantity, unitPrice, listPrice, reason);

    public int Id { get; private set; }
    public int LineNumber { get; private set; }
    public string ItemCode { get; private set; } = "";
    public string? Description { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal? ListPrice { get; private set; }
    public string? OverrideReason { get; private set; }
    public decimal Total => Rules.Money(Quantity * UnitPrice);
}

/// <summary>
/// What is offered to a customer, and until when. It takes its number when it is sent. An offer past its date can no longer
/// be accepted or made into an order; it is written again instead.
/// </summary>
public sealed class Quotation : AggregateRoot<int>, ITenantOwned
{
    public const int MaxLines = 200;
    public const int ReferenceMaxLength = 100;
    public const int TextMaxLength = 500;
    public const int UserMaxLength = 100;
    private const int PartyCodeMaxLength = 30;

    private readonly List<QuotationLine> _lines = [];

    private Quotation() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string? Number { get; private set; }
    public string CustomerCode { get; private set; } = "";
    public string Currency { get; private set; } = "";
    public string? PriceListCode { get; private set; }
    public QuotationStatus Status { get; private set; }
    public DateOnly QuotationDate { get; private set; }
    public DateOnly ValidUntil { get; private set; }
    public string? Reference { get; private set; }
    public string? Notes { get; private set; }

    /// <summary>The order made from it.</summary>
    public int? OrderId { get; private set; }

    public string CreatedBy { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
    public int Version { get; private set; }

    public IReadOnlyList<QuotationLine> Lines => _lines;
    public decimal Total => Rules.Money(_lines.Sum(l => l.Total));

    /// <summary>Sent, and past its date: nobody can say yes to it any more.</summary>
    public bool IsExpired(DateOnly today) => Status == QuotationStatus.Sent && ValidUntil < today;

    public static Quotation Create(
        string companyCode, string customerCode, string currency, string? priceListCode, DateOnly date, DateOnly validUntil, string? reference, string? notes,
        IReadOnlyList<PricedLine> lines, string createdBy, DateTimeOffset now)
    {
        var quotation = new Quotation
        {
            CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength),
            Currency = currency,
            Status = QuotationStatus.Draft,
            CreatedBy = Rules.Text(createdBy, UserMaxLength, "user") ?? throw new DomainException("A user is needed."),
            CreatedAt = now
        };
        quotation.Set(customerCode, priceListCode, date, validUntil, reference, notes, lines);
        return quotation;
    }

    public void Update(string customerCode, string? priceListCode, DateOnly date, DateOnly validUntil, string? reference, string? notes, IReadOnlyList<PricedLine> lines)
    {
        Require("changed", QuotationStatus.Draft);
        Set(customerCode, priceListCode, date, validUntil, reference, notes, lines);
        Version++;
    }

    public bool NeedsNumber => Number is null;

    public void Send(string? numberIfNew, DateOnly today)
    {
        Require("sent", QuotationStatus.Draft);
        if (_lines.Count == 0) throw new DomainException("A quotation needs at least one line.");
        if (ValidUntil < today) throw new DomainException("The quotation is valid until a date that has passed.");
        Number ??= numberIfNew ?? throw new InvalidOperationException("A first sending takes a number.");
        Status = QuotationStatus.Sent;
        Version++;
    }

    /// <summary>Takes a sent quotation back to a draft, to be changed and sent again (it keeps its number).</summary>
    public void Reopen()
    {
        Require("reopened", QuotationStatus.Sent);
        Status = QuotationStatus.Draft;
        Version++;
    }

    public void Accept(DateOnly today)
    {
        Require("accepted", QuotationStatus.Sent);
        if (IsExpired(today)) throw new DomainException($"{Number} was valid until {ValidUntil:yyyy-MM-dd}.");
        Status = QuotationStatus.Accepted;
        Version++;
    }

    public void Decline()
    {
        Require("declined", QuotationStatus.Sent, QuotationStatus.Accepted);
        Status = QuotationStatus.Declined;
        Version++;
    }

    /// <summary>Marks the quotation as made into an order; <see cref="LinkOrder"/> says which once the order is saved.</summary>
    public void Convert(DateOnly today, int orderId)
    {
        Require("made into an order", QuotationStatus.Sent, QuotationStatus.Accepted);
        if (ValidUntil < today) throw new DomainException($"{Number} was valid until {ValidUntil:yyyy-MM-dd}.");
        (OrderId, Status) = (orderId == 0 ? null : orderId, QuotationStatus.Converted);
        Version++;
    }

    /// <summary>Records the order made from this quotation (its id is known once it is saved).</summary>
    public void LinkOrder(int orderId) => OrderId = orderId;

    private void Require(string what, params QuotationStatus[] allowed)
    {
        if (!allowed.Contains(Status))
            throw new DomainException($"{Number ?? "The quotation"} is {Status.ToString().ToLowerInvariant()}, so it cannot be {what}.");
    }

    private void Set(string customerCode, string? priceListCode, DateOnly date, DateOnly validUntil, string? reference, string? notes, IReadOnlyList<PricedLine> inputs)
    {
        if (validUntil < date) throw new DomainException("The quotation is not valid until before its date.");
        if (inputs.Count > MaxLines) throw new DomainException($"A quotation has at most {MaxLines} lines.");
        var lines = new List<QuotationLine>();
        foreach (var input in inputs)
        {
            var (item, description, price, reason) = LineRules.Check(input);
            lines.Add(new QuotationLine(lines.Count + 1, item, description, input.Quantity, price, input.ListPrice, reason));
        }
        CustomerCode = Rules.Code(customerCode, PartyCodeMaxLength);
        PriceListCode = string.IsNullOrWhiteSpace(priceListCode) ? null : Rules.Code(priceListCode);
        (QuotationDate, ValidUntil) = (date, validUntil);
        Reference = Rules.Text(reference, ReferenceMaxLength, "reference");
        Notes = Rules.Text(notes, TextMaxLength, "notes");
        _lines.Clear();
        _lines.AddRange(lines);
    }
}

public sealed class QuotationSpec : SingleResultSpecification<Quotation>
{
    public QuotationSpec(string companyCode, int id) => Query.Where(q => q.CompanyCode == companyCode && q.Id == id);
}

/// <summary>The quotation another module asked for, found by the reference it was made under (for example "CRM:" and a key).</summary>
public sealed class QuotationByReferenceSpec : SingleResultSpecification<Quotation>
{
    public QuotationByReferenceSpec(string companyCode, string reference) => Query.Where(q => q.CompanyCode == companyCode && q.Reference == reference);
}

public sealed class QuotationByNumberSpec : SingleResultSpecification<Quotation>
{
    public QuotationByNumberSpec(string companyCode, string number) => Query.Where(q => q.CompanyCode == companyCode && q.Number == number);
}

public sealed class QuotationPageSpec : Specification<Quotation>
{
    public QuotationPageSpec(string companyCode, QuotationStatus? status, string? customer, int skip, int take) =>
        Query.Where(q => q.CompanyCode == companyCode && (status == null || q.Status == status) && (customer == null || q.CustomerCode == customer))
            .OrderByDescending(q => q.QuotationDate).ThenByDescending(q => q.Id).Skip(skip).Take(take).AsNoTracking();
}

public sealed class QuotationCountSpec : Specification<Quotation>
{
    public QuotationCountSpec(string companyCode, QuotationStatus? status, string? customer) =>
        Query.Where(q => q.CompanyCode == companyCode && (status == null || q.Status == status) && (customer == null || q.CustomerCode == customer));
}
