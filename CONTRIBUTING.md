# Contributing to NuciNotifications.Client

This document covers the guidelines and processes for contributing to this project, including how to report issues, suggest enhancements, submit code changes, and follow project standards.

## 📑 Table of Contents

- [Table of Contents](#-table-of-contents)
- [How to Contribute](#-how-to-contribute)
  - [Reporting Issues](#reporting-issues)
  - [Suggesting Enhancements](#suggesting-enhancements)
  - [Code Contributions](#code-contributions)
    - [Prerequisites](#prerequisites)
    - [Development Setup](#development-setup)
    - [Making Changes](#making-changes)
    - [Pull Request Guidelines](#pull-request-guidelines)
  - [Testing](#testing)
  - [Documentation](#documentation)
- [Code of Conduct](#-code-of-conduct)
- [Security](#-security)
- [License](#-license)
- [Getting Assistance](#-getting-assistance)

## 🤝 How to Contribute

### Reporting Issues

- Search existing issues first.
- Use the issue templates if available.
- Provide clear reproduction steps.
- Include environment details.

### Suggesting Enhancements

- Explain the use case and expected behaviour.
- Consider implementation complexity.

### Code Contributions

#### Prerequisites

- .NET 10 SDK

#### Development Setup

```bash
# Clone the repository
git clone https://github.com/hmlendea/nucinotifications.client.git
cd nucinotifications.client

# Install dependencies
dotnet restore
```

#### Making Changes

1. Fork the repository.
2. Create a feature branch: `git checkout -b feature/your-feature-name`
3. Make your changes.
4. Run tests: `dotnet test NuciNotifications.Client.slnx`
6. Commit with clear and descriptive messages.
7. Push to your fork.
8. Open a Pull Request.

#### Pull Request Guidelines

- Target the `master` branch.
- Keep PRs focused and atomic.
- Revise documentation if applicable.
- Include tests for any new functionality.
- Ensure the CI checks pass (`.NET` workflow and `Security` workflow).

### Testing

```bash
# Run all tests
dotnet test NuciNotifications.Client.slnx

# Run the unit test suite
dotnet test NuciNotifications.Client.UnitTests/NuciNotifications.Client.UnitTests.csproj

# Run the integration test suite
dotnet test NuciNotifications.Client.IntegrationTests/NuciNotifications.Client.IntegrationTests.csproj

# Run the architecture and convention tests
dotnet test NuciNotifications.Client.ArchitectureTests/NuciNotifications.Client.ArchitectureTests.csproj
```

### Documentation

- Revise relevant docs for changes.
- Follow the documentation style guide.
- Preview changes locally if possible.

## 📋 Code of Conduct

This project follows the [Code of Conduct](./CODE_OF_CONDUCT.md).

## 🔒 Security

Report security vulnerabilities per the [Security Policy](./SECURITY.md).

## 📄 License

By contributing, you agree that your contributions will be licensed under the GNU General Public License v3.0 or later.

## ❓ Getting Assistance

- [GitHub Issues](https://github.com/hmlendea/nucinotifications.client/issues): use for questions and project assistance.
- Check existing discussions and documentation first.