using Domain.Enums;

namespace Application.StoreMode.Cash.Dtos.Response;

public class StoreCashOrderResponse
{
    /// <summary>"in" (mədaxil: customer payment) or "out" (məxaric: supplier payment).</summary>
    public string Kind { get; set; } = default!;

    /// <summary>The id of the customer or supplier payment, used to open or cancel it.</summary>
    public int Id { get; set; }

    public string DocumentNo { get; set; } = default!;
    public DateTime DateUtc { get; set; }

    /// <summary>The till of the shift the money went through; supplier payments are not tied to a till.</summary>
    public int? RegisterId { get; set; }
    public string? RegisterName { get; set; }

    public int PartyId { get; set; }
    public string PartyName { get; set; } = default!;
    public string? PartyCode { get; set; }

    public decimal Amount { get; set; }
    public StorePaymentMethod Method { get; set; }

    /// <summary>The basis (əsas): the reference written with the payment.</summary>
    public string? Basis { get; set; }
    public string? Note { get; set; }
    public string? AuthorName { get; set; }

    public bool IsReversed { get; set; }
    public DateTime? ReversedAtUtc { get; set; }
    public string? ReverseReason { get; set; }
}
