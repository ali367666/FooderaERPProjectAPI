namespace Domain.Enums;

public enum StorePaymentMethod
{
    Cash = 1,
    Card = 2,
    Bonus = 3,
    GiftCard = 4,
    Debt = 5,
    /// <summary>Value of goods handed back in an exchange, used up as payment for the new goods.</summary>
    ReturnCredit = 6,
    /// <summary>Paying a supplier by bank transfer (not used for sales).</summary>
    BankTransfer = 7
}
