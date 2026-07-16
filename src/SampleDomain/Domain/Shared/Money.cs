using EricksonLopez.SharedKernel.Domain;
using EricksonLopez.SharedKernel.Results;

namespace SampleDomain.Domain.Shared;

/// <summary>Monetary value with currency — immutable, structurally equal.</summary>
public sealed class Money : ValueObject
{
    public decimal Amount { get; }
    public string Currency { get; }

    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public static Money Of(decimal amount, string currency)
    {
        if (amount < 0)
            throw new ArgumentException("Amount cannot be negative.", nameof(amount));
        if (string.IsNullOrWhiteSpace(currency) || currency.Length != 3)
            throw new ArgumentException("Currency must be a 3-letter ISO code.", nameof(currency));
        return new(amount, currency.ToUpperInvariant());
    }

    public static readonly Money Zero = new(0, "USD");

    public Result<Money> Add(Money other)
    {
        if (Currency != other.Currency)
            return Error.Validation("Money.CurrencyMismatch",
                $"Cannot add {Currency} and {other.Currency}.");
        return new Money(Amount + other.Amount, Currency);
    }

    public Result<Money> Subtract(Money other)
    {
        if (Currency != other.Currency)
            return Error.Validation("Money.CurrencyMismatch",
                $"Cannot subtract {Currency} and {other.Currency}.");
        if (Amount < other.Amount)
            return Error.Validation("Money.NegativeResult",
                "Subtraction would result in a negative amount.");
        return new Money(Amount - other.Amount, Currency);
    }

    public Money Multiply(int factor)
    {
        if (factor < 0) throw new ArgumentException("Factor cannot be negative.", nameof(factor));
        return new Money(Amount * factor, Currency);
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Amount;
        yield return Currency;
    }

    public override string ToString() => $"{Amount:F2} {Currency}";
}
