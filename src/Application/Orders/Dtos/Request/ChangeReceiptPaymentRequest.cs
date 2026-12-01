namespace Application.Orders.Dtos.Request;

public class ChangeReceiptPaymentRequest
{
    /// <summary>Which payment of the receipt; empty when the receipt has only one (or none).</summary>
    public int? PaymentId { get; set; }

    /// <summary>"Cash" or "Card".</summary>
    public string Method { get; set; } = default!;

    /// <summary>The bank of a card payment (required for Card).</summary>
    public int? BankId { get; set; }

    /// <summary>Why the receipt is corrected - kept in the audit log.</summary>
    public string Reason { get; set; } = default!;
}
