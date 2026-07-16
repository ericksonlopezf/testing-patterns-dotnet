using AwesomeAssertions;
using NetArchTest.Rules;
using SampleDomain.Application;
using SampleDomain.Domain.Orders;
using SampleDomain.Infrastructure;

namespace Ch04.ArchitectureTests;

// ═══════════════════════════════════════════════════════════════════════════════
// CHAPTER 4: ARCHITECTURE TESTS WITH NETARCHTEST.RULES
//
// Architecture tests enforce structural constraints that code reviews often miss.
// They run in CI and prevent architectural drift over time.
//
// What to enforce:
//   - Dependency rules (Domain must not know about Infrastructure)
//   - Naming conventions (all *Repository interfaces must be in Application/)
//   - Access modifiers (Domain types must be sealed or abstract)
//   - Layering (Application must not reference Infrastructure directly)
//
// IMPORTANT: These tests reflect the ACTUAL structure of SampleDomain.
// If the structure changes, update these tests — they are documentation.
// ═══════════════════════════════════════════════════════════════════════════════

file static class Assemblies
{
    public static readonly System.Reflection.Assembly SampleDomain =
        typeof(Order).Assembly;
}

public sealed class DependencyRuleTests
{
    /// <summary>
    /// Domain layer must not reference Application or Infrastructure.
    /// Domain is the innermost circle in Clean Architecture.
    /// </summary>
    [Fact]
    public void Domain_ShouldNotDependOn_ApplicationLayer()
    {
        var result = Types.InAssembly(Assemblies.SampleDomain)
            .That()
            .ResideInNamespace("SampleDomain.Domain")
            .ShouldNot()
            .HaveDependencyOn("SampleDomain.Application")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            because: "Domain layer must be independent of Application orchestration");
    }

    [Fact]
    public void Domain_ShouldNotDependOn_InfrastructureLayer()
    {
        var result = Types.InAssembly(Assemblies.SampleDomain)
            .That()
            .ResideInNamespace("SampleDomain.Domain")
            .ShouldNot()
            .HaveDependencyOn("SampleDomain.Infrastructure")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            because: "Domain must never depend on Infrastructure");
    }

    /// <summary>
    /// Application layer must not depend on Infrastructure.
    /// Application only knows about interfaces (defined in Application itself).
    /// </summary>
    [Fact]
    public void Application_ShouldNotDependOn_Infrastructure()
    {
        var result = Types.InAssembly(Assemblies.SampleDomain)
            .That()
            .ResideInNamespace("SampleDomain.Application")
            .ShouldNot()
            .HaveDependencyOn("SampleDomain.Infrastructure")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            because: "Application layer defines interfaces, Infrastructure implements them — not the other way");
    }
}

public sealed class NamingConventionTests
{
    /// <summary>
    /// All types in the Infrastructure namespace must end with a conventional suffix.
    /// </summary>
    [Fact]
    public void Infrastructure_Repositories_ShouldEndWith_Repository()
    {
        var result = Types.InAssembly(Assemblies.SampleDomain)
            .That()
            .ResideInNamespace("SampleDomain.Infrastructure")
            .And()
            .ImplementInterface(typeof(IOrderRepository))
            .Should()
            .HaveNameEndingWith("Repository")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            because: "Repository implementations must follow the *Repository naming convention");
    }

    /// <summary>
    /// Application service interfaces should start with "I".
    /// </summary>
    [Fact]
    public void Application_Interfaces_ShouldStartWith_I()
    {
        var result = Types.InAssembly(Assemblies.SampleDomain)
            .That()
            .ResideInNamespace("SampleDomain.Application")
            .And()
            .AreInterfaces()
            .Should()
            .HaveNameStartingWith("I")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            because: "All interfaces must follow the I-prefix naming convention");
    }
}

public sealed class TypeDesignTests
{
    /// <summary>
    /// Domain entities must be sealed — prevents accidental inheritance
    /// that would bypass domain invariants.
    /// </summary>
    [Fact]
    public void DomainEntities_ShouldBeSealed()
    {
        var result = Types.InAssembly(Assemblies.SampleDomain)
            .That()
            .ResideInNamespace("SampleDomain.Domain")
            .And()
            .AreClasses()
            .And()
            .AreNotAbstract()
            .Should()
            .BeSealed()
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            because: "Concrete domain types must be sealed to prevent inheritance that bypasses invariants");
    }

    /// <summary>
    /// Application services must not be static — they must be injectable.
    /// </summary>
    [Fact]
    public void ApplicationServices_ShouldNotBeStatic()
    {
        var result = Types.InAssembly(Assemblies.SampleDomain)
            .That()
            .ResideInNamespace("SampleDomain.Application")
            .And()
            .HaveNameEndingWith("Service")
            .ShouldNot()
            .BeStatic()
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            because: "Application services must be injectable (non-static) for testability");
    }
}
