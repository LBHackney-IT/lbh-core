# Hackney.Core.Testing.Sns NuGet Package

**Project reference: `Hackney.Core.Testing.Sns`**

This package helps test services that publish to SNS. It provides:

- An **`ISnsFixture`** that creates FIFO topics against a local SNS endpoint (typically Localstack) and wires a verifier per topic
- An **`ISnsEventVerifier`** per topic that subscribes a temporary SQS queue so tests can assert that the expected event was raised

Publishing in the app under test usually still comes from [`Hackney.Core.Sns`](../../Hackney.Core.Sns/README.md) (`AddSnsGatewayAndClient` / `ISnsGateway`). This package is the test-side fixture around that setup.

Upgrading from the previous major? See the [migration guide](MIGRATION.md).

- [Prerequisites](#Prerequisites)
- [Configuring the Sns fixture](#Configuring-the-Sns-fixture)
- [Verifying events](#Verifying-events)
- [ISnsFixture](#ISnsFixture)
- [ISnsEventVerifier](#ISnsEventVerifier)
- [Migration](MIGRATION.md)

## Prerequisites

- Localstack (or another local SNS/SQS endpoint) must be running.
- Register the production SNS client before the fixture (`AddSnsGatewayAndClient()` from `Hackney.Core.Sns`).
- Set local-mode environment variables (or equivalent appsettings). Factory examples typically set:

| Name | Typical value |
| :--- | :------------ |
| `Sns_LocalMode` | `true` |
| `Localstack_SnsServiceUrl` | `http://localhost:4566` |

`SnsFixture` uses an `IAmazonSQS` client for temporary verifier queues. Resolution order:

1. If an `IAmazonSQS` is already registered in DI (or passed to the constructor), that instance is used
2. Otherwise the fixture creates an SQS client from `Localstack_SnsServiceUrl` (required in that case)

Typical use of factories only sets the env var and does not register SQS itself. Supplying `IAmazonSQS` is useful when you already have a Localstack-configured client, or in unit tests that mock AWS.

Topic names passed to `CreateSnsTopic` should end with `.fifo` (the fixture also sets FIFO topic attributes).

Calling `ConfigureSnsFixture()` registers `ISnsFixture` → `SnsFixture` as a singleton (`TryAdd`, so a second call does not duplicate it). Topic verifiers are **not** registered in DI — `CreateSnsTopic` creates them, and tests obtain them via `GetSnsEventVerifier` / `GetSnsEventVerifier(topicName)`.

This package is built with **nullable reference types** enabled. Non-NRT consumers do not need to change anything; null arguments still fail at runtime via argument checks. NRT-enabled consumers should treat nullable returns as such — especially `GetSnsEventVerifier()` / `GetSnsEventVerifier(topicName)` (`ISnsEventVerifier?`) and `LastException` (`Exception?`).

## Configuring the Sns fixture

The fixture is created by the mock application factory on the xunit collection (not the other way around). Call `CreateSnsTopic` once per topic the code under test publishes to. Each call:

1. Creates the SNS topic and stores its ARN in the given environment variable
2. Registers a topic-scoped `ISnsEventVerifier` with its **own** temporary SQS queue (`test-messages-{topicBase}.fifo`)

Dispose the fixture when the factory is disposed so topics, subscriptions, and queues are torn down. Prefer `DisposeAsync` when the caller can await; sync `Dispose()` still waits for the same cleanup. Prefer `CreateSnsTopicAsync` / `PurgeAllQueueMessagesAsync` when the caller can await; the sync methods wait for the same work.

### Api projects

#### 1. Create / modify the mock web application factory

```csharp
using Hackney.Core.Sns;
using Hackney.Core.Testing.Sns;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Net.Http;

namespace SomeApplication.Tests
{
    public class MockWebApplicationFactory<TStartup>
        : WebApplicationFactory<TStartup> where TStartup : class
    {
        // Expose the fixture so xunit test classes can verify SNS events and purge queues.
        public ISnsFixture SnsFixture { get; private set; }
        public HttpClient Client { get; private set; }

        public MockWebApplicationFactory()
        {
            // Point Hackney.Core.Sns at Localstack instead of real AWS.
            EnsureEnvVarConfigured("Sns_LocalMode", "true");
            // SnsFixture builds its SQS client from this URL (same endpoint as local SNS).
            EnsureEnvVarConfigured("Localstack_SnsServiceUrl", "http://localhost:4566");

            Client = CreateClient();
        }

        private static void EnsureEnvVarConfigured(string name, string defaultValue)
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(name)))
                Environment.SetEnvironmentVariable(name, defaultValue);
        }

        private bool _disposed;

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_disposed)
            {
                // Tear down topics, subscriptions, and temporary queues created for the run.
                SnsFixture?.Dispose();
                base.Dispose(true);
                _disposed = true;
            }
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureAppConfiguration(b => b.AddEnvironmentVariables())
                .UseStartup<Startup>();
            builder.ConfigureServices(services =>
            {
                // App SNS client/gateway used by code under test (Hackney.Core.Sns).
                services.AddSnsGatewayAndClient();
                // Register ISnsFixture so tests can create topics and verify events.
                services.ConfigureSnsFixture();

                var serviceProvider = services.BuildServiceProvider();

                // Resolve once for this factory / xunit collection lifetime.
                SnsFixture = serviceProvider.GetRequiredService<ISnsFixture>();
                // Create each topic the app publishes to; ARN is stored in the env var name you pass.
                SnsFixture.CreateSnsTopic<EntityEventSns>("things.fifo", "THINGS_SNS_ARN");
                // Multiple topics: call CreateSnsTopic once each, then look verifiers up by topic name.
                // SnsFixture.CreateSnsTopic<EntityEventSns>("tenure.fifo", "TENURE_SNS_ARN");
            });
        }
    }
}
```

#### 2. Create an xunit collection

```csharp
using Xunit;

namespace SomeApplication.Tests
{
    // Share one factory (and therefore one SnsFixture) across tests; disable parallelization for Localstack state safety.
    [CollectionDefinition("AppTest collection", DisableParallelization = true)]
    public class AppTestCollection : ICollectionFixture<MockWebApplicationFactory<Startup>>
    {
        // This class has no code, and is never created. Its purpose is simply
        // to be the place to apply [CollectionDefinition] and all the
        // ICollectionFixture<> interfaces.
    }
}
```

### Non-Api projects

Non-Api projects build an `IHostBuilder` instead of `WebApplicationFactory`.

#### 1. Create / modify the mock application factory

```csharp
using Hackney.Core.Sns;
using Hackney.Core.Testing.Sns;
using Hackney.Core.Testing.Shared;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;

namespace SomeApplication.Tests
{
    public class MockApplicationFactory : IDisposable
    {
        // Expose the fixture so xunit test classes can verify SNS events and purge queues.
        public ISnsFixture SnsFixture { get; private set; }

        public MockApplicationFactory()
        {
            // Point Hackney.Core.Sns at Localstack instead of real AWS.
            EnsureEnvVarConfigured("Sns_LocalMode", "true");
            // SnsFixture builds its SQS client from this URL (same endpoint as local SNS).
            EnsureEnvVarConfigured("Localstack_SnsServiceUrl", "http://localhost:4566");
            CreateHostBuilder().Build();
        }

        private static void EnsureEnvVarConfigured(string name, string defaultValue)
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(name)))
                Environment.SetEnvironmentVariable(name, defaultValue);
        }

        private bool _disposed;

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing && !_disposed)
            {
                // Tear down topics, subscriptions, and temporary queues created for the run.
                SnsFixture?.Dispose();
                _disposed = true;
            }
        }

        public IHostBuilder CreateHostBuilder() => Host.CreateDefaultBuilder(null)
           .ConfigureAppConfiguration(b => b.AddEnvironmentVariables())
           .ConfigureServices((hostContext, services) =>
           {
               // App SNS client/gateway used by code under test (Hackney.Core.Sns).
               services.AddSnsGatewayAndClient();
               // Register ISnsFixture so tests can create topics and verify events.
               services.ConfigureSnsFixture();

               var serviceProvider = services.BuildServiceProvider();

               LogCallAspectFixture.SetupLogCallAspect();

               // Resolve once for this factory / xunit collection lifetime.
               SnsFixture = serviceProvider.GetRequiredService<ISnsFixture>();
               // Create each topic the app publishes to; ARN is stored in the env var name you pass.
               SnsFixture.CreateSnsTopic<EntityEventSns>("things.fifo", "THINGS_SNS_ARN");
           });
    }
}
```

#### 2. Create an xunit collection

```csharp
using Xunit;

namespace SomeApplication.Tests
{
    // Share one factory (and therefore one SnsFixture) across tests; disable parallelization for Localstack state safety.
    [CollectionDefinition("AppTest collection", DisableParallelization = true)]
    public class AppTestCollection : ICollectionFixture<MockApplicationFactory>
    {
        // This class has no code, and is never created. Its purpose is simply
        // to be the place to apply [CollectionDefinition] and all the
        // ICollectionFixture<> interfaces.
    }
}
```

### Using the xunit collection

- Put `[Collection("AppTest collection")]` on the test class.
- Take the mock factory in the constructor and read `SnsFixture` from it.
- Between tests, purge queues so leftover messages do not fail the next assertion.

```csharp
using Hackney.Core.Testing.Sns;
using System;
using Xunit;

namespace SomeApplication.Tests.V1.E2ETests
{
    // Opt into the shared factory / SnsFixture collection defined above.
    [Collection("AppTest collection")]
    public class SomeSnsGatewayTests : IDisposable
    {
        private readonly ISnsFixture _snsFixture;

        public SomeSnsGatewayTests(MockWebApplicationFactory<Startup> appFactory)
        {
            // Grab the fixture created in ConfigureWebHost / CreateHostBuilder.
            _snsFixture = appFactory.SnsFixture;
        }

        public void Dispose()
        {
            // Clear temporary queues between tests so the next run does not see stale messages.
            _snsFixture?.PurgeAllQueueMessages();
        }
    }
}
```

**Not purging between tests may result in: `No SQS messages received.`** (or assertions seeing a previous test’s message).

## Verifying events

Each verifier only sees messages for **its** topic. Resolve the verifier, then pass an action that throws if the payload is wrong:

```csharp
public async Task ThenTheThingCreatedEventIsRaised(ISnsFixture snsFixture)
{
    var apiResult = await ExtractResultFromHttpResponse(_lastResponse).ConfigureAwait(false);

    // Assert on the deserialized SNS payload; throw if anything is wrong.
    Action<EntityEventSns> verifyFunc = (actual) =>
    {
        actual.EntityId.Should().Be(apiResult.TargetId);
        actual.EventType.Should().Be(EventConstants.CREATED);
        // ...
    };

    // One topic registered: parameterless get is enough.
    var snsVerifier = snsFixture.GetSnsEventVerifier();

    // Several topics registered: pass the same name used in CreateSnsTopic.
    // var snsVerifier = snsFixture.GetSnsEventVerifier("things.fifo");

    // Prefer AssertSnsEventPublished — throws LastException (or a fallback) when no message matches.
    await snsVerifier.AssertSnsEventPublished(verifyFunc);

    // Or the bool form if you need custom handling:
    // var isValid = await snsVerifier.TryVerifySnsEventPublished(verifyFunc);
    // if (!isValid && snsVerifier.LastException is not null)
    //     throw snsVerifier.LastException;
}
```

| Lookup | When to use |
| :----- | :---------- |
| `GetSnsEventVerifier()` | Exactly one topic was created. Returns `null` if none; throws `InvalidOperationException` if more than one (cannot infer which verifier). Annotated as `ISnsEventVerifier?`. |
| `GetSnsEventVerifier(topicName)` | Multiple topics, or you want an explicit topic. Returns `null` if that topic was not registered. Annotated as `ISnsEventVerifier?`. |

## ISnsFixture

Injected into the mock application factory; used by tests to create topics and obtain verifiers.

#### Properties

| Property | Description |
| :------- | :---------- |
| `SimpleNotificationService` | `IAmazonSimpleNotificationService` used for topic operations (constructor-injected). |
| `AmazonSQS` | `IAmazonSQS` used by verifiers for temporary queues. Optional constructor/DI parameter; if omitted, created from `Localstack_SnsServiceUrl`. |

#### Methods

| Method | Description |
| :----- | :---------- |
| `CreateSnsTopicAsync<T>` / `CreateSnsTopic<T>` | Creates a FIFO topic, sets `topicArnEnvVarName` to the ARN, and registers a verifier. Optional `snsAttrs` is an `IReadOnlyDictionary<string, string>` that is **copied** (the caller’s map is not mutated); FIFO attributes are then applied. Calling again with the same `topicName` disposes the previous verifier before recreating. Prefer async when the caller can await. |
| `GetSnsEventVerifier()` / `GetSnsEventVerifier(topicName)` | Resolves the topic’s verifier — see [Verifying events](#Verifying-events). |
| `PurgeAllQueueMessagesAsync` / `PurgeAllQueueMessages` | Purges every registered verifier’s temporary queue (use between tests). Prefer async when the caller can await. |
| `Dispose` / `DisposeAsync` | Unsubscribes, deletes topics, and deletes temporary queues for all registered verifiers. Prefer async when the caller can await. |

## ISnsEventVerifier

One instance per topic. Creation sets up a temporary FIFO SQS queue unique to that topic and subscribes it so published events can be read in tests.

Normal usage goes through `ISnsFixture.CreateSnsTopic` / `CreateSnsTopicAsync` (which register the verifier) and `GetSnsEventVerifier`. You do not need to construct a verifier yourself.

If you need a verifier without the fixture (advanced / unit tests), use `SnsEventVerifier.CreateAsync(...)` — there is no public constructor.

`CreateSnsTopicAsync` uses `CreateAsync`, so topic + queue + subscribe are fully async on that path. Sync `CreateSnsTopic` still waits on the same work.

#### Properties

| Property | Description |
| :------- | :---------- |
| `LastException` | Last failure from `TryVerifySnsEventPublished` (e.g. no messages, or the verify action threw). Annotated as `Exception?`. |

#### Methods / factories

| Member | Description |
| :----- | :---------- |
| `CreateAsync` (static on `SnsEventVerifier`) | Async factory: creates the temporary queue, subscribes it, returns a ready verifier. |
| `AssertSnsEventPublished<T>` | Same receive/verify loop as `TryVerifySnsEventPublished`, but throws on failure (uses `LastException`). Prefer this in tests. |
| `TryVerifySnsEventPublished<T>` | Receives messages from the temporary queue and runs the verify action against each until one succeeds; returns `bool` and sets `LastException` on failure. |
| `PurgeQueueMessages` | Purges this verifier’s temporary queue. |
| `Dispose` / `DisposeAsync` | Unsubscribes, deletes the topic, and deletes the temporary queue. Prefer async when the caller can await. |
