using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.DataModel;

namespace Hackney.Core.Testing.DynamoDb;

/// <summary>
/// Fixture used to set up a local DynamoDB instance for tests where a "real" endpoint is required
/// (typically DynamoDB Local).
/// </summary>
/// <remarks>
/// Resolve via <c>ConfigureDynamoDbFixture()</c> after registering the DynamoDB client and context
/// (e.g. <c>ConfigureDynamoDB()</c> from <c>Hackney.Core.DynamoDb</c>).
/// <para>
/// <see cref="IDisposable.Dispose"/> and <see cref="IAsyncDisposable.DisposeAsync"/> delete entities
/// registered by <see cref="SaveEntityAsync{T}"/>. Prefer <see cref="IAsyncDisposable.DisposeAsync"/>
/// when the caller can await; sync <see cref="IDisposable.Dispose"/> waits for the same cleanup.
/// </para>
/// <para>
/// Prefer <see cref="EnsureTablesExistAsync"/> when the caller can await; sync
/// <see cref="EnsureTablesExist"/> waits for the same work.
/// </para>
/// </remarks>
public interface IDynamoDbFixture : IAsyncDisposable, IDisposable
{
    /// <summary>
    /// The DynamoDB context used for entity save/delete in tests.
    /// </summary>
    IDynamoDBContext DynamoDbContext { get; }

    /// <summary>
    /// The low-level DynamoDB client used for table operations (e.g. create table).
    /// </summary>
    IAmazonDynamoDB DynamoDb { get; }

    /// <summary>
    /// Creates the required table(s) on the configured DynamoDB instance.
    /// If a table already exists, <see cref="Amazon.DynamoDBv2.Model.ResourceInUseException"/> is not rethrown.
    /// </summary>
    /// <param name="tables">Table definitions to create. Must not be null; entries must not be null.</param>
    /// <remarks>
    /// Prefer <see cref="EnsureTablesExistAsync"/> when the caller can await; this sync method waits for the same work.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="tables"/> or a table entry is null, or a required
    /// <see cref="TableDef"/> member (<see cref="TableDef.KeyType"/>, or <see cref="TableDef.RangeKeyType"/>
    /// when a range key name is set) is null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// Thrown when <see cref="TableDef.Name"/> or <see cref="TableDef.KeyName"/> is null or empty.
    /// </exception>
    void EnsureTablesExist(IEnumerable<TableDef> tables);

    /// <summary>
    /// Creates the required table(s) on the configured DynamoDB instance.
    /// If a table already exists, <see cref="Amazon.DynamoDBv2.Model.ResourceInUseException"/> is not rethrown.
    /// </summary>
    /// <param name="tables">Table definitions to create. Must not be null; entries must not be null.</param>
    /// <param name="cancellationToken">Token used for each create-table call.</param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="tables"/> or a table entry is null, or a required
    /// <see cref="TableDef"/> member (<see cref="TableDef.KeyType"/>, or <see cref="TableDef.RangeKeyType"/>
    /// when a range key name is set) is null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// Thrown when <see cref="TableDef.Name"/> or <see cref="TableDef.KeyName"/> is null or empty.
    /// </exception>
    Task EnsureTablesExistAsync(IEnumerable<TableDef> tables, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves the supplied entity to the configured DynamoDB instance and registers it for automatic
    /// deletion when the fixture is disposed.
    /// </summary>
    /// <typeparam name="T">The entity type.</typeparam>
    /// <param name="entity">The entity instance to save. Must not be null.</param>
    /// <returns>A task that completes when the save has finished.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="entity"/> is null.</exception>
    Task SaveEntityAsync<T>(T entity) where T : class;
}
