# Hackney.Core.Tests.Testing.Sns

This project contains unit tests for the `Hackney.Core.Testing.Sns` package.

These are mocked unit tests; they do not require Localstack or a real SNS/SQS endpoint.

## Why these tests exist

`Hackney.Core.Testing.Sns` is itself a test helper: consuming APIs import it into their test projects to register a fixture, create topics, verify published events, and clean up. Downstream suites treat that surface as a stable contract.

A successful package build only proves types still compile. It does not prove that:

- `ConfigureSnsFixture` still registers the expected `ISnsFixture` singleton (verifiers are fixture-created, not DI-registered)
- `CreateSnsTopic` still creates FIFO topics, copies caller attributes, sets the ARN env var, and registers a topic-scoped verifier with a unique queue
- Multi-topic lookup still requires a topic name, and parameterless get still fails when more than one topic is registered
- `SnsEventVerifier` still creates/subscribes a queue, verifies SNS envelopes, and tears down on dispose
- Runtime null/empty guards still reject bad arguments from non-NRT consumers

Regressions of that kind still compile, then break consumer test hosts first. These unit tests lock the public behavioural interface of the helper package so SDK and target-framework upgrades cannot change that contract unnoticed.

## Classes under test

| Class | What the tests protect |
|---|---|
| `ServiceCollectionExtensions` | `ConfigureSnsFixture`: null guard, singleton `ISnsFixture` only (no `ISnsEventVerifier` DI registration), idempotent `TryAdd`, fluent return, resolve with injected SNS + SQS |
| `SnsFixture` | Constructor (null SNS, Localstack URL required when SQS omitted, injected clients exposed); `CreateSnsTopic` / `CreateSnsTopicAsync` (arg guards, FIFO attrs, env ARN, attribute copy, null attrs, unique queues, dispose previous verifier on same-topic recreate); `GetSnsEventVerifier` (none / one / many / by name / null-empty name); `PurgeAllQueueMessages` / `PurgeAllQueueMessagesAsync` and `Dispose` / `DisposeAsync` |
| `SnsEventVerifier` | Constructed directly in unit tests (or via fixture `CreateSnsTopic`); constructor guards and FIFO queue + subscribe setup; `VerifySnsEventRaised` (null verify fn, no messages, match, verify throw, empty body); purge; `Dispose` / `DisposeAsync` idempotence |
| `ISnsFixture` / `ISnsEventVerifier` | Interfaces only; fixture covered via DI resolution; verifier covered via concrete behaviour |

## Run the tests

From the repository root:

```bash
dotnet test Hackney.Core.Tests/Hackney.Core.Tests.Testing.Sns/Hackney.Core.Tests.Testing.Sns.csproj
```
