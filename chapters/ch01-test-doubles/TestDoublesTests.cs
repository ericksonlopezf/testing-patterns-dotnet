using AwesomeAssertions;
using NSubstitute;
using SampleDomain.Application;
using SampleDomain.Domain.Orders;
using SampleDomain.Domain.Shared;
using SampleDomain.Infrastructure;

namespace Ch01.TestDoubles;

// ═══════════════════════════════════════════════════════════════════════════════
// CHAPTER 1: TEST DOUBLES
//
// The four types of test doubles, when to use each, and how they differ:
//
//  ┌──────────┬──────────────────────────────────────────────────────────────┐
//  │ Double   │ What it does                                                 │
//  ├──────────┼──────────────────────────────────────────────────────────────┤
//  │ Fake     │ Working implementation, simplified (e.g., in-memory DB)      │
//  │ Stub     │ Returns pre-configured values, no assertions                 │
//  │ Mock     │ Pre-programmed expectations — asserts HOW it was called      │
//  │ Spy      │ Records calls for later assertion — asserts THAT it was called│
//  └──────────┴──────────────────────────────────────────────────────────────┘
// ═══════════════════════════════════════════════════════════════════════════════

// ─── Test helpers ─────────────────────────────────────────────────────────────

file static class OrderFactory
{
    public static Order CreateWithLines(Guid? customerId = null)
    {
        var order = Order.Create(customerId ?? Guid.NewGuid());
        order.AddLine(Guid.NewGuid(), "Widget", 2, Money.Of(10m, "USD"));
        return order;
    }
}

// ─── 1. FAKE — Working in-memory implementation ───────────────────────────────

public sealed class FakeTests
{
    /// <summary>
    /// A Fake is a simplified but working implementation.
    /// InMemoryOrderRepository is a Fake — it actually stores and retrieves data.
    /// Use Fakes when state across multiple calls matters.
    /// </summary>
    [Fact]
    public async Task Fake_InMemoryRepository_PersistsAndRetrieves()
    {
        // Arrange
        var repo = new InMemoryOrderRepository(); // Fake
        var order = Order.Create(Guid.NewGuid());

        // Act
        await repo.SaveAsync(order);
        var retrieved = await repo.FindAsync(order.Id);

        // Assert
        retrieved.Should().NotBeNull();
        retrieved!.Id.Should().Be(order.Id);
        repo.Count.Should().Be(1);
    }

    [Fact]
    public async Task Fake_IsDistinct_FromStub_BecauseItHasWorkingState()
    {
        var repo = new InMemoryOrderRepository();
        var order = OrderFactory.CreateWithLines();

        await repo.SaveAsync(order);
        order.Cancel("Changed mind");
        await repo.SaveAsync(order); // Update

        var retrieved = await repo.FindAsync(order.Id);
        retrieved!.Status.Should().Be(OrderStatus.Cancelled);
        repo.Count.Should().Be(1); // Same order, not duplicate
    }
}

// ─── 2. STUB — Pre-configured return values ───────────────────────────────────

public sealed class StubTests
{
    /// <summary>
    /// A Stub returns pre-set values. It does NOT assert how it was called.
    /// Use Stubs to control indirect inputs to the system under test.
    /// NSubstitute makes Stubs with .Returns(value).
    /// </summary>
    [Fact]
    public async Task Stub_InventoryService_ReturnsAvailable_WhenStubbed()
    {
        // Arrange
        var repo = new InMemoryOrderRepository();
        var emailStub = Substitute.For<IEmailService>(); // We don't care about email here
        var inventoryStub = Substitute.For<IInventoryService>();

        // Configure stub: always say stock is available
        inventoryStub
            .IsAvailableAsync(Arg.Any<Guid>(), Arg.Any<int>())
            .Returns(true);

        var order = OrderFactory.CreateWithLines();
        repo.Seed(order);

        var service = new OrderApplicationService(repo, emailStub, inventoryStub);

        // Act
        var result = await service.SubmitOrderAsync(new SubmitOrderCommand(order.Id, "customer@test.com"));

        // Assert — we test the system's response to the stub's return value
        result.IsSuccess.Should().BeTrue();
        (await repo.FindAsync(order.Id))!.Status.Should().Be(OrderStatus.Submitted);
    }

    [Fact]
    public async Task Stub_InventoryService_ReturnsUnavailable_BlocksSubmission()
    {
        var repo = new InMemoryOrderRepository();
        var emailStub = Substitute.For<IEmailService>();
        var inventoryStub = Substitute.For<IInventoryService>();

        // Stub: out of stock
        inventoryStub
            .IsAvailableAsync(Arg.Any<Guid>(), Arg.Any<int>())
            .Returns(false);

        var order = OrderFactory.CreateWithLines();
        repo.Seed(order);

        var service = new OrderApplicationService(repo, emailStub, inventoryStub);
        var result = await service.SubmitOrderAsync(new SubmitOrderCommand(order.Id, "c@test.com"));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Inventory.Insufficient");
    }
}

// ─── 3. MOCK — Asserts HOW a dependency was called ───────────────────────────

public sealed class MockTests
{
    /// <summary>
    /// A Mock pre-programs expected calls and VERIFIES they happened.
    /// Use Mocks to test behaviour/interactions, not state.
    /// WARNING: Too many mocks = brittle tests. Prefer Fakes for state, Mocks only for side-effects.
    /// </summary>
    [Fact]
    public async Task Mock_EmailService_MustBeCalled_WithCorrectEmailOnSuccess()
    {
        // Arrange
        var repo = new InMemoryOrderRepository();
        var emailMock = Substitute.For<IEmailService>(); // This is both stub + mock in NSubstitute
        var inventoryStub = Substitute.For<IInventoryService>();
        inventoryStub.IsAvailableAsync(Arg.Any<Guid>(), Arg.Any<int>()).Returns(true);

        var order = OrderFactory.CreateWithLines();
        repo.Seed(order);
        var customerEmail = "customer@example.com";

        var service = new OrderApplicationService(repo, emailMock, inventoryStub);

        // Act
        await service.SubmitOrderAsync(new SubmitOrderCommand(order.Id, customerEmail));

        // Assert — VERIFY the interaction happened with the right arguments
        await emailMock.Received(1)
            .SendOrderConfirmationAsync(customerEmail, order.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Mock_EmailService_ShouldNotBeCalled_WhenSubmissionFails()
    {
        var repo = new InMemoryOrderRepository();
        var emailMock = Substitute.For<IEmailService>();
        var inventoryStub = Substitute.For<IInventoryService>();
        inventoryStub.IsAvailableAsync(Arg.Any<Guid>(), Arg.Any<int>()).Returns(false);

        var order = OrderFactory.CreateWithLines();
        repo.Seed(order);

        var service = new OrderApplicationService(repo, emailMock, inventoryStub);
        await service.SubmitOrderAsync(new SubmitOrderCommand(order.Id, "c@test.com"));

        // Email must NOT be sent when order submission fails
        await emailMock.DidNotReceive()
            .SendOrderConfirmationAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Mock_InventoryService_ReserveAsync_CalledOncePerLine()
    {
        var repo = new InMemoryOrderRepository();
        var emailStub = Substitute.For<IEmailService>();
        var inventoryMock = Substitute.For<IInventoryService>();
        inventoryMock.IsAvailableAsync(Arg.Any<Guid>(), Arg.Any<int>()).Returns(true);

        var order = Order.Create(Guid.NewGuid());
        order.AddLine(Guid.NewGuid(), "Widget", 1, Money.Of(10m, "USD"));
        order.AddLine(Guid.NewGuid(), "Gadget", 2, Money.Of(20m, "USD"));
        repo.Seed(order);

        var service = new OrderApplicationService(repo, emailStub, inventoryMock);
        await service.SubmitOrderAsync(new SubmitOrderCommand(order.Id, "c@test.com"));

        // One Reserve per line — 2 lines = 2 Reserve calls
        await inventoryMock.Received(2)
            .ReserveAsync(Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }
}

// ─── 4. SPY — Records calls for later assertion ───────────────────────────────

/// <summary>
/// A Spy is a manually-written class that records its calls.
/// In NSubstitute, Received() is the spy mechanism — but hand-rolled Spies
/// are more readable and less coupled to a mocking framework.
/// </summary>
file sealed class SpyEmailService : IEmailService
{
    private readonly List<(string Email, Guid OrderId)> _calls = [];

    public Task SendOrderConfirmationAsync(string emailAddress, Guid orderId, CancellationToken ct = default)
    {
        _calls.Add((emailAddress, orderId));
        return Task.CompletedTask;
    }

    // Spy API — for assertions
    public int CallCount => _calls.Count;
    public IReadOnlyList<(string Email, Guid OrderId)> Calls => _calls;
    public bool WasCalledWith(string email, Guid orderId) =>
        _calls.Any(c => c.Email == email && c.OrderId == orderId);
}

public sealed class SpyTests
{
    [Fact]
    public async Task Spy_EmailService_RecordsCalls_ForLaterAssertion()
    {
        var repo = new InMemoryOrderRepository();
        var emailSpy = new SpyEmailService(); // Hand-rolled Spy
        var inventoryStub = Substitute.For<IInventoryService>();
        inventoryStub.IsAvailableAsync(Arg.Any<Guid>(), Arg.Any<int>()).Returns(true);

        var order = OrderFactory.CreateWithLines();
        repo.Seed(order);

        var service = new OrderApplicationService(repo, emailSpy, inventoryStub);
        await service.SubmitOrderAsync(new SubmitOrderCommand(order.Id, "spy@example.com"));

        // Assert using the Spy's recorded state
        emailSpy.CallCount.Should().Be(1);
        emailSpy.WasCalledWith("spy@example.com", order.Id).Should().BeTrue();
    }
}
