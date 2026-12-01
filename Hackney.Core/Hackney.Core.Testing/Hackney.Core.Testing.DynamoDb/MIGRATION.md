# Hackney.Core.Testing.DynamoDb migrations

Breaking changes between major versions. Each section is only what you must change, with short before/after examples.

---

## v1 → v2

**v1:** `netstandard2.1`, `Hackney.Core.DynamoDb` 1.x. **v2:** `net10.0`, `Hackney.Core.DynamoDb` 2.x, NRT enabled. Retarget the test project and bump those package versions.

### `IDynamoDbFixture.EnsureTablesExist` parameter type

`List<TableDef>` → `IEnumerable<TableDef>`. Passing a `List<TableDef>` still compiles.

```csharp
// v1 / v2
fixture.EnsureTablesExist(_tables);
```

### `TableDef` secondary index lists are get-only

Do not assign a new `List<>`. Add into the existing list.

```csharp
// v1
LocalSecondaryIndexes = new List<LocalSecondaryIndex> { localIndex }

// v2
LocalSecondaryIndexes = { localIndex }
// or: table.LocalSecondaryIndexes.Add(localIndex);
```

Same for `GlobalSecondaryIndexes`.

### `TableDef` sort key nullability

`RangeKeyName` / `RangeKeyType` are `string?` / `ScalarAttributeType?`. `RangeKeyType` is required when `RangeKeyName` is set.

```csharp
// v1 / v2 — no sort key
new TableDef { Name = "Things", KeyName = "id", KeyType = ScalarAttributeType.S }

// v2 — with sort key
new TableDef
{
    Name = "Notes",
    KeyName = "targetId",
    KeyType = ScalarAttributeType.S,
    RangeKeyName = "id",
    RangeKeyType = ScalarAttributeType.S
}
```

### `TableDef.AttributeTypes` (non-string index keys)

v1 always registered missing GSI/LSI key attributes as `S`. v2 still defaults to `S`, but non-string index keys must be declared or Local won’t match real schemas.

```csharp
AttributeTypes = { ["createdAt"] = ScalarAttributeType.N }
```

### `IDynamoDbFixture` dispose

Also implements `IAsyncDisposable`. Prefer `DisposeAsync` when you can await; sync `Dispose()` remains.

```csharp
// v1
fixture.Dispose();

// v2
await fixture.DisposeAsync();
```

v1 kept a **static** shared cleanup list and did not reliably await deletes. v2 cleanup is **per fixture instance** and awaits deletes — don’t assume cross-fixture shared cleanup.

### Behaviour (no signature change, but migrate assumptions)

- `DynamoDbFixture` is `sealed`.
- Null/empty `Name`, `KeyName`, null `KeyType` (and null `RangeKeyType` when a range key is set) throw at `EnsureTablesExist`.

### Optional (v2 additions)

```csharp
await fixture.EnsureTablesExistAsync(_tables);
```
