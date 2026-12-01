using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.DataModel;
using Amazon.DynamoDBv2.Model;

namespace Hackney.Core.Testing.DynamoDb;

/// <inheritdoc />
public sealed class DynamoDbFixture : IDynamoDbFixture
{
    /// <inheritdoc />
    public IDynamoDBContext DynamoDbContext { get; }

    /// <inheritdoc />
    public IAmazonDynamoDB DynamoDb { get; }

    private readonly List<Func<Task>> _cleanup = [];
    private bool _disposed;

    /// <summary>
    /// Creates a fixture that uses the given context and client.
    /// </summary>
    /// <param name="dynamoDbContext">DynamoDB context used for Save/Delete.</param>
    /// <param name="dynamoDb">Low-level DynamoDB client used for table create.</param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="dynamoDbContext"/> or <paramref name="dynamoDb"/> is null.
    /// </exception>
    public DynamoDbFixture(IDynamoDBContext dynamoDbContext, IAmazonDynamoDB dynamoDb)
    {
        // Non-NRT consumers can still pass null; reject at the boundary.
        ArgumentNullException.ThrowIfNull(dynamoDbContext);
        ArgumentNullException.ThrowIfNull(dynamoDb);
        DynamoDbContext = dynamoDbContext;
        DynamoDb = dynamoDb;
    }

    /// <inheritdoc cref="IDisposable.Dispose" />
    public void Dispose()
    {
        DisposeAsync().AsTask().GetAwaiter().GetResult();
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc cref="IAsyncDisposable.DisposeAsync" />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        foreach (var cleanup in _cleanup)
            await cleanup().ConfigureAwait(false);

        _cleanup.Clear();
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    public void EnsureTablesExist(IEnumerable<TableDef> tables) =>
        EnsureTablesExistAsync(tables).ConfigureAwait(false).GetAwaiter().GetResult();

    /// <inheritdoc />
    public async Task EnsureTablesExistAsync(IEnumerable<TableDef> tables, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tables);

        foreach (var table in tables)
        {
            ArgumentNullException.ThrowIfNull(table);
            ArgumentException.ThrowIfNullOrEmpty(table.Name, nameof(TableDef.Name));
            ArgumentException.ThrowIfNullOrEmpty(table.KeyName, nameof(TableDef.KeyName));
            ArgumentNullException.ThrowIfNull(table.KeyType, nameof(TableDef.KeyType));

            try
            {
                var request = BuildCreateTableRequest(table);
                await DynamoDb.CreateTableAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (ResourceInUseException)
            {
                // It already exists :-)
            }
        }
    }

    /// <inheritdoc />
    public async Task SaveEntityAsync<T>(T entity) where T : class
    {
        ArgumentNullException.ThrowIfNull(entity);

        await DynamoDbContext.SaveAsync(entity).ConfigureAwait(false);
        _cleanup.Add(async () =>
        {
            try
            {
                await DynamoDbContext.DeleteAsync(entity).ConfigureAwait(false);
            }
            catch (ConditionalCheckFailedException ex)
            {
                // Ignore this exception as it means the entity has already been deleted
                Console.WriteLine($"Delete failed: {ex.Message}");
            }
        });
    }

    private static CreateTableRequest BuildCreateTableRequest(TableDef table)
    {
        var keySchema = new List<KeySchemaElement> { new(table.KeyName, KeyType.HASH) };
        var attributes = new List<AttributeDefinition> { new(table.KeyName, table.KeyType) };

        if (!string.IsNullOrEmpty(table.RangeKeyName))
        {
            var rangeKeyType = table.RangeKeyType;
            ArgumentNullException.ThrowIfNull(rangeKeyType, nameof(TableDef.RangeKeyType));

            keySchema.Add(new KeySchemaElement(table.RangeKeyName, KeyType.RANGE));
            attributes.Add(new AttributeDefinition(table.RangeKeyName, rangeKeyType));
        }

        foreach (var localIndex in table.LocalSecondaryIndexes)
        {
            ArgumentNullException.ThrowIfNull(localIndex);
            var indexRangeKey = localIndex.KeySchema.FirstOrDefault(y => y.KeyType == KeyType.RANGE);
            if (indexRangeKey is not null)
                AddAttributeIfMissing(attributes, indexRangeKey.AttributeName, table);
        }

        foreach (var globalIndex in table.GlobalSecondaryIndexes)
        {
            ArgumentNullException.ThrowIfNull(globalIndex);
            foreach (var key in globalIndex.KeySchema)
                AddAttributeIfMissing(attributes, key.AttributeName, table);
        }

        return new CreateTableRequest(table.Name,
            keySchema,
            attributes,
            new ProvisionedThroughput(3, 3))
        {
            LocalSecondaryIndexes = table.LocalSecondaryIndexes,
            GlobalSecondaryIndexes = table.GlobalSecondaryIndexes
        };
    }

    private static void AddAttributeIfMissing(
        List<AttributeDefinition> attributes,
        string attributeName,
        TableDef table)
    {
        // CreateTable requires an AttributeDefinition for every key attribute named in KeySchema
        // (table keys and index keys). Table PK/SK are already added above — skip duplicates.
        if (attributes.Any(x => x.AttributeName == attributeName))
            return;

        attributes.Add(new AttributeDefinition(attributeName, ResolveIndexAttributeType(table, attributeName)));
    }

    private static ScalarAttributeType ResolveIndexAttributeType(TableDef table, string attributeName)
    {
        if (table.AttributeTypes.TryGetValue(attributeName, out var attributeType))
        {
            ArgumentNullException.ThrowIfNull(attributeType, nameof(TableDef.AttributeTypes));
            return attributeType;
        }

        // Backward-compatible default when the consumer omits AttributeTypes (string keys).
        return ScalarAttributeType.S;
    }
}
