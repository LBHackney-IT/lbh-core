# Hackney.Core.Tests.Credentials.Abstractions

This project contains unit tests for `Hackney.Core.Credentials.Abstractions`. It covers credential source creation and resolution, dependency-injection registration, extension members, and the public `CredentialReference` contract.

## Run the tests

From the repository root:

```bash
dotnet test Hackney.Core.Tests/Hackney.Core.Tests.Credentials.Abstractions/Hackney.Core.Tests.Credentials.Abstractions.csproj
```

To collect OpenCover coverage:

```bash
dotnet test Hackney.Core.Tests/Hackney.Core.Tests.Credentials.Abstractions/Hackney.Core.Tests.Credentials.Abstractions.csproj --collect:"XPlat Code Coverage;Format=opencover" --results-directory ./coverage
```
