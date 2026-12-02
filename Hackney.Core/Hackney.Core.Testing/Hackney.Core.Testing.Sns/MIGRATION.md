# Hackney.Core.Testing.Sns migrations

Breaking changes between major versions. Each section is only what you must change, with short before/after examples.

---

## v1 → v2

**v1:** `netstandard2.1`, AWS SDK 3.x. **v2:** `net10.0`, AWS SDK 4.x, ME.DI 10.x. Retarget the test project and align those package versions.

### `ConfigureSnsFixture`

Only `ISnsFixture` is registered. Do not resolve `ISnsEventVerifier` from DI.

```csharp
// v1
var verifier = sp.GetService<ISnsEventVerifier>();

// v2
var fixture = sp.GetRequiredService<ISnsFixture>();
fixture.CreateSnsTopic<EntityEventSns>("things.fifo", "THINGS_SNS_ARN");
var verifier = fixture.GetSnsEventVerifier("things.fifo");
```

### `ISnsFixture.GetSnsEventVerifier`

`GetSnsEventVerifier<T>()` removed. Look up by topic name (or use the parameterless overload when exactly one topic exists).

```csharp
// v1
var verifier = fixture.GetSnsEventVerifier<EntityEventSns>();

// v2
var verifier = fixture.GetSnsEventVerifier("things.fifo");
// or, if only one topic: fixture.GetSnsEventVerifier();
```

### `ISnsFixture.CreateSnsTopic` attributes

Parameter is `IReadOnlyDictionary<string, string>?`. The fixture copies it (caller map is no longer mutated with FIFO keys).

```csharp
// v1 — fixture mutated `attrs`
var attrs = new Dictionary<string, string> { ["DisplayName"] = "Things" };
fixture.CreateSnsTopic<EntityEventSns>("things.fifo", "THINGS_SNS_ARN", attrs);

// v2 — same call; `attrs` unchanged after return
fixture.CreateSnsTopic<EntityEventSns>("things.fifo", "THINGS_SNS_ARN", attrs);
```

### `ISnsFixture` / `ISnsEventVerifier` dispose

Both also implement `IAsyncDisposable`. Prefer `DisposeAsync` when you can await; sync `Dispose()` remains.

```csharp
// v1
fixture.Dispose();

// v2
await fixture.DisposeAsync();
```

### `ISnsEventVerifier.VerifySnsEventRaised` → `TryVerifySnsEventPublished` / `AssertSnsEventPublished`

`VerifySnsEventRaised` is renamed to `TryVerifySnsEventPublished` (`Task<bool>` + `LastException`).  
`AssertSnsEventPublished` is new: same check, but throws on failure so you drop the bool/`LastException` boilerplate.

```csharp
Action<EntityEventSns> match = actual => { /* assert payload */ };

// v1 — soft bool, then fail the test yourself
var ok = await verifier.VerifySnsEventRaised(match);
if (!ok && verifier.LastException != null)
    throw verifier.LastException;

// v2 — same soft bool (e.g. assert event was *not* published)
var published = await verifier.TryVerifySnsEventPublished(match);
published.Should().BeFalse();

// v2 — usual “must have been published” path (replaces v1 bool + throw)
await verifier.AssertSnsEventPublished(match);
```

`LastException` is now `Exception?` (null-check under NRT).

### `SnsEventVerifier` construction

Public constructor removed. Use `CreateAsync` only if you construct a verifier outside the fixture (rare).

```csharp
// v1
var verifier = new SnsEventVerifier(amazonSqs, snsClient, topicArn);

// v2
var verifier = await SnsEventVerifier.CreateAsync(
    amazonSqs, snsClient, topicArn, "test-messages-things.fifo");
```

### Behaviour (no signature change, but migrate assumptions)

- Temporary queues are per topic: `test-messages-{topicBase}.fifo` (v1 always used `test-messages.fifo`).
- `PurgeAllQueueMessages` awaits purges (v1 did not). Prefer `PurgeAllQueueMessagesAsync` when awaiting.
- Recreating the same topic name disposes the previous verifier first.
- `SnsFixture` / `SnsEventVerifier` are `sealed`.

### Optional (v2 additions)

```csharp
await fixture.CreateSnsTopicAsync<EntityEventSns>("things.fifo", "THINGS_SNS_ARN");
await fixture.PurgeAllQueueMessagesAsync();
```
