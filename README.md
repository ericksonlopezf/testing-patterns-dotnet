# testing-patterns-dotnet

[![CI](https://img.shields.io/github/actions/workflow/status/ericksonlopezf/testing-patterns-dotnet/ci.yml?branch=main&style=for-the-badge&logo=githubactions&logoColor=white&label=CI)](https://github.com/ericksonlopezf/testing-patterns-dotnet/actions)
[![.NET](https://img.shields.io/badge/.NET_10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg?style=for-the-badge)](LICENSE)

A curated reference guide to **advanced testing patterns in .NET 10**, built around a single realistic domain (Order Management) so every pattern can be compared against the same production code.

> This is not a beginner's testing tutorial. It assumes you know xUnit and basic Dapper/EF. The focus is on *test quality*, *architecture enforcement*, and *performance validation*.

---

## Structure

```
src/
└── SampleDomain/          ← Shared domain (Orders, Money, Application Service)
    ├── Domain/Orders/     ← Order aggregate, Money value object
    ├── Application/       ← OrderApplicationService + interfaces (IOrderRepository, IEmailService, ...)
    └── Infrastructure/    ← InMemoryOrderRepository (canonical Fake)

chapters/
├── ch01-test-doubles/     ← Fake, Stub, Mock, Spy with NSubstitute
├── ch02-mutation-testing/ ← Tests that kill Stryker mutations
├── ch03-property-based/   ← FsCheck: commutativity, identity, roundtrip, invariants
├── ch04-architecture/     ← NetArchTest.Rules: dependency rules, naming, type design
├── ch05-integration/      ← Testcontainers + Respawn: isolation without DROP/CREATE
└── ch06-performance/      ← NBomber: throughput and latency at load
```

---

## Chapter 1 — Test Doubles

**Tools:** NSubstitute, AwesomeAssertions

The four types of test doubles and when to use each:

| Double | What it does | When to use |
|---|---|---|
| **Fake** | Working implementation, simplified (in-memory DB) | When state across calls matters |
| **Stub** | Returns pre-configured values, no assertions | To control indirect inputs |
| **Mock** | Pre-programmed expectations — verifies HOW it was called | For critical side-effects (email, events) |
| **Spy** | Records calls for later assertion | When you want readability over framework magic |

Key insight: **over-mocking is an antipattern**. Prefer Fakes for stateful dependencies; reserve Mocks for observable side-effects.

```bash
dotnet test chapters/ch01-test-doubles
```

---

## Chapter 2 — Mutation Testing

**Tools:** Stryker.NET (CLI), AwesomeAssertions

Mutation testing measures **test quality**, not coverage. Each test is annotated with the mutation it kills:

```csharp
/// KILLS: Arithmetic mutation `Amount + other.Amount` → `Amount - other.Amount`
[Fact]
public void Add_ShouldSumAmounts()
```

Run Stryker:
```bash
cd src/SampleDomain
dotnet tool restore
dotnet stryker --config-file stryker-config.json
```

Target: **≥ 80% mutation score** on Domain and Application layers.

---

## Chapter 3 — Property-Based Testing

**Tools:** FsCheck, AwesomeAssertions

Properties tested on `Money`:
- Commutativity: `Add(a, b) == Add(b, a)` (500 random inputs)
- Identity: `Add(a, Zero) == a` (500 random inputs)
- Associativity: `(a + b) + c == a + (b + c)` (200 random inputs)
- Roundtrip: `(a + b) - b == a` (500 random inputs)
- Invariants: `Amount ≥ 0` always, `CurrencyMismatch` always fails

FsCheck generates random inputs and **shrinks** failures to the minimal counterexample.

```bash
dotnet test chapters/ch03-property-based
```

---

## Chapter 4 — Architecture Tests

**Tools:** NetArchTest.Rules, AwesomeAssertions

Enforces at CI time:
- `Domain` → must not depend on `Application` or `Infrastructure`
- `Application` → must not depend on `Infrastructure`
- All interfaces must start with `I`
- Repository implementations must end with `Repository`
- Concrete domain types must be `sealed`
- Application services must not be `static`

```bash
dotnet test chapters/ch04-architecture
```

---

## Chapter 5 — Integration Testing Patterns

**Tools:** Testcontainers.PostgreSql, Respawn, Dapper, AwesomeAssertions

**Patterns demonstrated:**

1. **`IClassFixture<PostgreSqlFixture>`** — one container per test class, shared across tests
2. **Respawn** — resets data between tests (ms) instead of DROP/CREATE (hundreds of ms)
3. **`ON DELETE CASCADE` verification** — schema constraint tests

Requires Docker Desktop or Docker Engine.

```bash
dotnet test chapters/ch05-integration
```

---

## Chapter 6 — Performance Testing

**Tools:** NBomber

Two scenarios run against `OrderApplicationService` (in-process, no DB):
- `submit_order`: 100 → 500 req/s ramp (load simulation)
- `find_order`: 1000 req/s constant (throughput ceiling)

Produces HTML/JSON report in `nbomber-results/`.

```bash
cd chapters/ch06-performance
dotnet run --configuration Release
```

---

## Running All Tests

```bash
# Unit, property, and architecture tests (Ch01-04)
dotnet test --filter "FullyQualifiedName!~Ch05" --configuration Release

# Integration tests (requires Docker)
dotnet test chapters/ch05-integration --configuration Release

# Mutation score (requires dotnet stryker CLI)
dotnet tool restore
cd src/SampleDomain && dotnet stryker

# Performance run
cd chapters/ch06-performance && dotnet run -c Release
```

---

## Related Repositories

| Repo | Role |
|---|---|
| [`dotnet-enterprise-api`](https://github.com/ericksonlopezf/dotnet-enterprise-api) | Production API where these patterns are applied |
| [`dotnet-shared-kernel`](https://github.com/ericksonlopezf/dotnet-shared-kernel) | Domain abstractions used in SampleDomain |
| [`dapper-extensions-pg`](https://github.com/ericksonlopezf/dapper-extensions-pg) | PostgreSQL extensions tested in Ch05 integration |

---

## License

MIT © [Erickson López](https://github.com/ericksonlopezf)
