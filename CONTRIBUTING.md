# Contributing to testing-patterns-dotnet

Thank you for your interest in contributing! This document provides guidelines for contributing to this project.

## Getting Started

1. **Fork** the repository
2. **Clone** your fork locally
3. Create a **feature branch** from `develop`: `git checkout -b feature/your-feature develop`
4. Make your changes
5. **Run tests** to ensure nothing is broken
6. **Commit** with a clear message
7. **Push** to your fork and create a **Pull Request** against `develop`

## Development Setup

```bash
# Clone
git clone https://github.com/<your-username>/testing-patterns-dotnet.git
cd testing-patterns-dotnet

# Restore and build
dotnet restore
dotnet build --configuration Release

# Run unit tests (Ch01-04)
dotnet test --filter "FullyQualifiedName!~Ch05" --configuration Release

# Run integration tests (requires Docker)
dotnet test chapters/ch05-integration --configuration Release

# Run mutation testing (requires dotnet-stryker tool)
dotnet tool restore
cd src/SampleDomain && dotnet stryker --config-file stryker-config.json

# Run performance tests
cd chapters/ch06-performance && dotnet run -c Release
```

> **Note:** Integration tests (Ch05) require Docker Desktop or Docker Engine. Performance tests (Ch06) generate reports in `nbomber-results/`.

## Code Standards

This project enforces strict code quality. Your PR must pass all of these:

- **TreatWarningsAsErrors** — zero warnings allowed
- **Nullable enabled** — all reference types must be annotated
- **WarningLevel 5** — maximum warning sensitivity
- **EnforceCodeStyleInBuild** — code style rules are build errors
- **ImplicitUsings disabled** — explicit usings for educational clarity
- **EditorConfig** — formatting rules in `.editorconfig`

## Pull Request Guidelines

- **One concern per PR** — keep changes focused
- **Include tests** — all patterns must have working test examples
- **Update CHANGELOG.md** — add your changes under `[Unreleased]`
- **Annotate test intent** — document which mutation/property/pattern each test demonstrates
- **Use the shared SampleDomain** — all chapters share the same domain model

## What to Contribute

- 🐛 Bug fixes with a failing test that proves the fix
- 📖 Documentation improvements and pattern explanations
- ✨ New testing patterns as additional chapters (open an issue first to discuss)
- ⚡ Improvements to existing chapter examples

## What NOT to Contribute

- ❌ Alternative domain models — the shared SampleDomain is intentional
- ❌ Breaking changes to existing chapter structure
- ❌ Generated files or build artifacts

## License

By contributing, you agree that your contributions will be licensed under the [MIT License](LICENSE).
