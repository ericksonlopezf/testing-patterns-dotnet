using AwesomeAssertions;
using SampleDomain.Domain.Orders;
using SampleDomain.Domain.Shared;

namespace Ch02.MutationTesting;

// ═══════════════════════════════════════════════════════════════════════════════
// CHAPTER 2: MUTATION TESTING WITH STRYKER.NET
//
// Mutation testing measures TEST QUALITY, not code coverage.
//
// How it works:
//   1. Stryker makes small changes (mutations) to production code.
//   2. If any test fails → mutation is KILLED (good test!)
//   3. If all tests pass → mutation SURVIVED (weak test, potential bug!)
//
// To run: dotnet stryker (requires `dotnet-tools.json` with stryker-net)
//
// What mutations Stryker introduces (examples):
//   - Arithmetic: `+` → `-`, `*` → `/`
//   - Conditional: `>` → `>=`, `==` → `!=`
//   - Logical: `&&` → `||`
//   - String: non-empty string → ""
//   - Boolean: `true` → `false`
//
// The goal: mutation score ≥ 80% for critical business logic.
// ═══════════════════════════════════════════════════════════════════════════════

public sealed class MoneyMutationTests
{
    // ─── These tests are designed to KILL specific mutations ──────────────────

    /// <summary>
    /// KILLS: Arithmetic mutation `Amount + other.Amount` → `Amount - other.Amount`
    /// </summary>
    [Fact]
    public void Add_ShouldSumAmounts()
    {
        var a = Money.Of(10m, "USD");
        var b = Money.Of(25m, "USD");

        var result = a.Add(b);

        result.IsSuccess.Should().BeTrue();
        result.Value.Amount.Should().Be(35m); // Not 10-25=-15
    }

    /// <summary>
    /// KILLS: Conditional mutation `Amount < other.Amount` → `Amount <= other.Amount`
    /// </summary>
    [Fact]
    public void Subtract_WhenAmountsAreEqual_ShouldSucceed_NotFail()
    {
        var a = Money.Of(10m, "USD");
        var b = Money.Of(10m, "USD");

        var result = a.Subtract(b);

        result.IsSuccess.Should().BeTrue();
        result.Value.Amount.Should().Be(0m); // Boundary: equal amounts should work
    }

    /// <summary>
    /// KILLS: Conditional mutation `Amount < other.Amount` → `Amount > other.Amount`
    /// </summary>
    [Fact]
    public void Subtract_WhenResultIsNegative_ShouldFail()
    {
        var a = Money.Of(5m, "USD");
        var b = Money.Of(10m, "USD");

        var result = a.Subtract(b);

        result.IsFailure.Should().BeTrue(); // 5 - 10 = negative → not allowed
    }

    /// <summary>
    /// KILLS: Arithmetic mutation `Amount * factor` → `Amount / factor`
    /// </summary>
    [Fact]
    public void Multiply_ShouldMultiplyAmount()
    {
        var money = Money.Of(7m, "USD");

        var result = money.Multiply(3);

        result.Amount.Should().Be(21m); // Not 7/3=2.33
    }

    /// <summary>
    /// KILLS: String mutation `currency.ToUpperInvariant()` → `""`
    /// </summary>
    [Fact]
    public void Of_ShouldNormalizeCurrencyToUppercase()
    {
        var money = Money.Of(10m, "usd");

        money.Currency.Should().Be("USD"); // Not empty string
    }

    /// <summary>
    /// KILLS: Conditional mutation `!= other.Currency` → `== other.Currency`
    /// </summary>
    [Fact]
    public void Add_DifferentCurrencies_ShouldFail()
    {
        var usd = Money.Of(10m, "USD");
        var eur = Money.Of(10m, "EUR");

        var result = usd.Add(eur);

        result.IsFailure.Should().BeTrue(); // Currency mismatch
        result.Error.Code.Should().Be("Money.CurrencyMismatch");
    }

    /// <summary>
    /// KILLS: Boundary mutations on factor validation `factor &lt; 0` → `factor &lt;= 0`
    /// </summary>
    [Fact]
    public void Multiply_ByZero_ShouldBeAllowed_AndReturnZeroAmount()
    {
        var money = Money.Of(100m, "USD");

        var result = money.Multiply(0);

        result.Amount.Should().Be(0m); // Zero is a valid multiplier
    }
}

public sealed class OrderMutationTests
{
    private static Order CreateDraftOrderWithLine()
    {
        var order = Order.Create(Guid.NewGuid());
        order.AddLine(Guid.NewGuid(), "Widget", 2, Money.Of(10m, "USD"));
        return order;
    }

    /// <summary>
    /// KILLS: Conditional mutation `Status != OrderStatus.Draft` → `Status == OrderStatus.Draft`
    /// </summary>
    [Fact]
    public void Submit_OnSubmittedOrder_ShouldFail()
    {
        var order = CreateDraftOrderWithLine();
        order.Submit(); // First submit
        var result = order.Submit(); // Second submit

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Order.AlreadySubmitted");
    }

    /// <summary>
    /// KILLS: Conditional mutation `_lines.Count == 0` → `_lines.Count != 0`
    /// </summary>
    [Fact]
    public void Submit_WithNoLines_ShouldFail()
    {
        var order = Order.Create(Guid.NewGuid()); // No lines

        var result = order.Submit();

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Order.NoLines");
    }

    /// <summary>
    /// KILLS: Conditional mutation `quantity &lt;= 0` → `quantity &lt; 0`
    /// </summary>
    [Fact]
    public void AddLine_WithZeroQuantity_ShouldFail()
    {
        var order = Order.Create(Guid.NewGuid());

        var result = order.AddLine(Guid.NewGuid(), "Widget", 0, Money.Of(10m, "USD"));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Order.InvalidQuantity");
    }

    /// <summary>
    /// KILLS: Mutation removing `RaiseDomainEvent` call
    /// </summary>
    [Fact]
    public void Submit_ShouldRaiseDomainEvent_WithCorrectData()
    {
        var customerId = Guid.NewGuid();
        var order = Order.Create(customerId);
        order.AddLine(Guid.NewGuid(), "Widget", 2, Money.Of(15m, "USD"));

        order.Submit();

        order.DomainEvents.Should().HaveCount(1);
        var evt = order.DomainEvents[0].Should().BeOfType<OrderPlacedEvent>().Subject;
        evt.CustomerId.Should().Be(customerId);
        evt.Total.Should().Be(30m); // 2 * 15
    }
}
