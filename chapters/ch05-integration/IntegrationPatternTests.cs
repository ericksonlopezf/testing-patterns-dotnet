using AwesomeAssertions;
using Dapper;
using Npgsql;
using Respawn;
using SampleDomain.Domain.Orders;
using SampleDomain.Domain.Shared;
using Testcontainers.PostgreSql;

namespace Ch05.IntegrationPatterns;

// ═══════════════════════════════════════════════════════════════════════════════
// CHAPTER 5: INTEGRATION TESTING PATTERNS WITH TESTCONTAINERS + RESPAWN
//
// Three patterns demonstrated:
//
// Pattern 1: IClassFixture — shared container per test class
//   ✓ Container starts once, tests share it
//   ✗ Tests can interfere via shared state — must clean between tests
//
// Pattern 2: Respawn — database reset between tests (not DROP/CREATE)
//   ✓ Much faster than recreating the schema per test
//   ✓ Works with FK constraints (topological delete order)
//
// Pattern 3: ICollectionFixture (shown in comments) — shared across classes
//   ✓ Maximum container reuse
//   ✗ Requires careful cleanup discipline
// ═══════════════════════════════════════════════════════════════════════════════

// ─── Pattern 1: IClassFixture with Respawn ────────────────────────────────────

/// <summary>
/// Shared fixture: starts one PostgreSQL container for the entire test class.
/// Respawn resets data (not schema) between each test.
/// </summary>
public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("integrationdb")
        .WithUsername("test")
        .WithPassword("test")
        .Build();

    private Respawner _respawner = null!;

    public NpgsqlConnection Connection { get; private set; } = null!;
    public string ConnectionString { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        ConnectionString = _container.GetConnectionString();
        Connection = new NpgsqlConnection(ConnectionString);
        await Connection.OpenAsync();

        await Connection.ExecuteAsync("""
            CREATE TABLE IF NOT EXISTS orders (
                id          UUID        NOT NULL PRIMARY KEY,
                customer_id UUID        NOT NULL,
                status      TEXT        NOT NULL DEFAULT 'Draft',
                total       NUMERIC     NOT NULL DEFAULT 0,
                created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW()
            );

            CREATE TABLE IF NOT EXISTS order_lines (
                id           UUID    NOT NULL PRIMARY KEY,
                order_id     UUID    NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
                product_id   UUID    NOT NULL,
                product_name TEXT    NOT NULL,
                quantity     INT     NOT NULL,
                unit_price   NUMERIC NOT NULL
            );
            """);

        // Configure Respawn to reset data without dropping schema
        _respawner = await Respawner.CreateAsync(
            Connection,
            new RespawnerOptions
            {
                DbAdapter = DbAdapter.Postgres,
                TablesToIgnore = [],
                SchemasToInclude = ["public"]
            });
    }

    /// <summary>Resets data between tests — fast (ms) vs DROP/CREATE (hundreds of ms).</summary>
    public Task ResetDatabaseAsync() => _respawner.ResetAsync(Connection);

    public async Task DisposeAsync()
    {
        await Connection.DisposeAsync();
        await _container.DisposeAsync();
    }
}

[Collection("PostgreSQL")]
public sealed class OrderPersistenceTests(PostgreSqlFixture db) : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    public Task InitializeAsync() => db.ResetDatabaseAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task PersistOrder_ThenRetrieve_ShouldReturnSameData()
    {
        var customerId = Guid.NewGuid();
        var orderId = Guid.NewGuid();

        await db.Connection.ExecuteAsync(
            "INSERT INTO orders (id, customer_id, status, total) VALUES (@Id, @CustomerId, @Status, @Total)",
            new { Id = orderId, CustomerId = customerId, Status = "Submitted", Total = 29.97m });

        var retrieved = await db.Connection.QuerySingleOrDefaultAsync(
            "SELECT id, customer_id, status, total FROM orders WHERE id = @Id",
            new { Id = orderId });

        ((Guid)retrieved!.id).Should().Be(orderId);
        ((string)retrieved.status).Should().Be("Submitted");
    }

    [Fact]
    public async Task Respawn_ShouldClearDataBetweenTests_NotSchema()
    {
        // This test runs AFTER the previous one — Respawn should have cleared the order
        var count = await db.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM orders");

        count.Should().Be(0, because: "Respawn resets data between tests");
    }

    [Fact]
    public async Task OrderLines_CascadeDelete_WhenOrderDeleted()
    {
        var orderId = Guid.NewGuid();

        await db.Connection.ExecuteAsync(
            "INSERT INTO orders (id, customer_id, status, total) VALUES (@Id, @CustomerId, @Status, @Total)",
            new { Id = orderId, CustomerId = Guid.NewGuid(), Status = "Draft", Total = 0m });

        await db.Connection.ExecuteAsync(
            "INSERT INTO order_lines (id, order_id, product_id, product_name, quantity, unit_price) VALUES (@Id, @OrderId, @ProductId, @Name, @Qty, @Price)",
            new { Id = Guid.NewGuid(), OrderId = orderId, ProductId = Guid.NewGuid(), Name = "Widget", Qty = 2, Price = 10m });

        await db.Connection.ExecuteAsync("DELETE FROM orders WHERE id = @Id", new { Id = orderId });

        var lineCount = await db.Connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM order_lines WHERE order_id = @OrderId", new { OrderId = orderId });

        lineCount.Should().Be(0, because: "ON DELETE CASCADE should remove lines with order");
    }
}

// ─── Pattern 2: Integration test with full domain flow ────────────────────────

[Collection("PostgreSQL")]
public sealed class OrderDomainIntegrationTests(PostgreSqlFixture db) : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    public Task InitializeAsync() => db.ResetDatabaseAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static Order CreateSubmittedOrder(Guid customerId)
    {
        var order = Order.Create(customerId);
        order.AddLine(Guid.NewGuid(), "Widget", 3, Money.Of(9.99m, "USD"));
        order.Submit();
        return order;
    }

    [Fact]
    public async Task FullFlow_CreateAndSubmitOrder_ShouldPersistCorrectState()
    {
        var customerId = Guid.NewGuid();
        var order = CreateSubmittedOrder(customerId);

        // Persist
        await db.Connection.ExecuteAsync(
            "INSERT INTO orders (id, customer_id, status, total) VALUES (@Id, @CustomerId, @Status, @Total)",
            new { Id = order.Id, CustomerId = order.CustomerId, Status = order.Status.ToString(), Total = order.Total.Amount });

        // Verify domain events were raised
        order.DomainEvents.Should().ContainSingle(e => e is OrderPlacedEvent);

        // Verify persisted state
        var persisted = await db.Connection.QuerySingleAsync(
            "SELECT status, total FROM orders WHERE id = @Id", new { Id = order.Id });

        ((string)persisted.status).Should().Be("Submitted");
        ((decimal)persisted.total).Should().Be(29.97m); // 3 * 9.99
    }
}
