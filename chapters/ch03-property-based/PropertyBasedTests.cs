using AwesomeAssertions;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using SampleDomain.Domain.Shared;

namespace Ch03.PropertyBased;

// ═══════════════════════════════════════════════════════════════════════════════
// CHAPTER 3: PROPERTY-BASED TESTING WITH FSCHECK
//
// Traditional testing: you specify EXAMPLES.
//   Assert.Equal(35, money.Add(10, 25));
//
// Property-based testing: you specify INVARIANTS (properties that must hold
// for ALL inputs FsCheck can generate).
//   forall(a, b): Add(a, b).Amount == a.Amount + b.Amount
//
// FsCheck generates hundreds of random inputs and tries to find a counterexample.
// When it finds one, it SHRINKS the failure to the minimal reproducing case.
//
// Property naming convention: names start with "Prop_" for clarity.
// ═══════════════════════════════════════════════════════════════════════════════

// ─── Custom generators ────────────────────────────────────────────────────────

file static class MoneyGenerators
{
    // Generates valid decimal amounts: 0 to 9999.99 with 2 decimal places
    public static Arbitrary<decimal> ValidAmount() =>
        Arb.From(Gen.Choose(0, 999999).Select(i => Math.Round(i / 100m, 2)));

    public static Arbitrary<Money> ValidMoney() =>
        Arb.From(ValidAmount().Generator.Select(a => Money.Of(a, "USD")));

    public static Arbitrary<(Money, Money)> TwoMoneySameCurrency() =>
        Arb.From(
            ValidMoney().Generator.Two()
                .Select(pair => (pair.Item1, pair.Item2)));
}

// ─── Money properties ─────────────────────────────────────────────────────────

public sealed class MoneyProperties
{
    /// <summary>
    /// Property: Commutativity — a + b == b + a
    /// Catches implementations that depend on operand order.
    /// </summary>
    [Property(MaxTest = 500)]
    public Property Prop_Add_IsCommutative()
    {
        var gen = MoneyGenerators.TwoMoneySameCurrency();
        return Prop.ForAll(gen, pair =>
        {
            var (a, b) = pair;
            var ab = a.Add(b);
            var ba = b.Add(a);

            return ab.IsSuccess && ba.IsSuccess && ab.Value == ba.Value;
        });
    }

    /// <summary>
    /// Property: Identity — a + 0 == a
    /// </summary>
    [Property(MaxTest = 500)]
    public Property Prop_Add_Zero_IsIdentity()
    {
        return Prop.ForAll(MoneyGenerators.ValidMoney(), money =>
        {
            var zero = Money.Of(0m, "USD");
            var result = money.Add(zero);
            return result.IsSuccess && result.Value == money;
        });
    }

    /// <summary>
    /// Property: Associativity — (a + b) + c == a + (b + c)
    /// </summary>
    [Property(MaxTest = 200)]
    public Property Prop_Add_IsAssociative()
    {
        var gen = MoneyGenerators.ValidMoney().Generator;
        var threeMoneys = Gen.Three(gen).ToArbitrary();

        return Prop.ForAll(threeMoneys, triple =>
        {
            var (a, b, c) = triple;
            var left = a.Add(b).Bind(ab => ab.Add(c));
            var right = b.Add(c).Bind(bc => a.Add(bc));

            return left.IsSuccess && right.IsSuccess && left.Value == right.Value;
        });
    }

    /// <summary>
    /// Property: Amount is always non-negative after Add
    /// </summary>
    [Property(MaxTest = 500)]
    public Property Prop_Add_AmountIsNeverNegative()
    {
        return Prop.ForAll(MoneyGenerators.TwoMoneySameCurrency(), pair =>
        {
            var (a, b) = pair;
            var result = a.Add(b);
            return result.IsSuccess && result.Value.Amount >= 0m;
        });
    }

    /// <summary>
    /// Property: Multiply by n then divide total by n returns original (within precision)
    /// a.Multiply(n).Amount / n ≈ a.Amount
    /// </summary>
    [Property(MaxTest = 200)]
    public Property Prop_Multiply_ScalesLinearly()
    {
        var moneyArb = MoneyGenerators.ValidMoney();
        var factorArb = Arb.From(Gen.Choose(1, 100));

        return Prop.ForAll<Money, int>(moneyArb, factorArb, (money, factor) =>
        {
            var multiplied = money.Multiply(factor);
            return multiplied.Amount == money.Amount * factor;
        });
    }

    /// <summary>
    /// Property: Subtract(a - a) == 0 for all a
    /// </summary>
    [Property(MaxTest = 500)]
    public Property Prop_Subtract_Self_IsZero()
    {
        return Prop.ForAll(MoneyGenerators.ValidMoney(), money =>
        {
            var result = money.Subtract(money);
            return result.IsSuccess && result.Value.Amount == 0m;
        });
    }

    /// <summary>
    /// Property: Add then Subtract is identity — (a + b) - b == a
    /// (roundtrip property)
    /// </summary>
    [Property(MaxTest = 500)]
    public Property Prop_Add_ThenSubtract_IsRoundtrip()
    {
        return Prop.ForAll(MoneyGenerators.TwoMoneySameCurrency(), pair =>
        {
            var (a, b) = pair;
            var result = a.Add(b).Bind(sum => sum.Subtract(b));
            return result.IsSuccess && result.Value == a;
        });
    }

    /// <summary>
    /// Property: Currency mismatch always fails — regardless of amounts
    /// </summary>
    [Property(MaxTest = 200)]
    public Property Prop_Add_DifferentCurrencies_AlwaysFails()
    {
        var amountArb = MoneyGenerators.ValidAmount();

        return Prop.ForAll<decimal, decimal>(amountArb, amountArb, (a, b) =>
        {
            var usd = Money.Of(a, "USD");
            var eur = Money.Of(b, "EUR");
            var result = usd.Add(eur);
            return result.IsFailure;
        });
    }
}

// ─── Example-based tests using xUnit (for comparison) ────────────────────────

public sealed class MoneyExampleTests
{
    [Theory]
    [InlineData(10, 20, 30)]
    [InlineData(0, 0, 0)]
    [InlineData(999.99, 0.01, 1000.00)]
    public void Add_ExampleBased(decimal a, decimal b, decimal expected)
    {
        var moneyA = Money.Of(a, "USD");
        var moneyB = Money.Of(b, "USD");

        var result = moneyA.Add(moneyB);

        result.IsSuccess.Should().BeTrue();
        result.Value.Amount.Should().Be(expected);
    }
}
