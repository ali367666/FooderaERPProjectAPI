namespace Domain.Enums;

public enum StoreBonusEntryType
{
    /// <summary>Earned from a sale.</summary>
    Earned = 1,
    /// <summary>Paid with on a sale.</summary>
    Spent = 2,
    /// <summary>Taken back because the goods it was earned on were returned or the sale cancelled.</summary>
    Reversal = 3,
    /// <summary>Given back because the goods it paid for were returned or the sale cancelled.</summary>
    Refund = 4,
    /// <summary>Corrected by hand with a reason.</summary>
    Adjustment = 5,
    /// <summary>Written off because it stayed unused longer than the company's bonus period.</summary>
    Expired = 6
}
