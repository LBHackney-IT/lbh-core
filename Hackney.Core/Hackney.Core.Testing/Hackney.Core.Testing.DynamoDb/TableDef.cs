using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;

namespace Hackney.Core.Testing.DynamoDb;

/// <summary>
/// Class representing a DynamoDb table definition.
/// Used by <see cref="IDynamoDbFixture.EnsureTablesExist(IEnumerable{TableDef})"/>
/// </summary>
public class TableDef
{
    /// <summary>Table name (required when passed to <see cref="IDynamoDbFixture.EnsureTablesExist"/>).</summary>
    public string Name { get; set; } = null!;

    /// <summary>Partition key attribute name (required).</summary>
    public string KeyName { get; set; } = null!;

    /// <summary>Partition key attribute type (required).</summary>
    public ScalarAttributeType KeyType { get; set; } = null!;

    /// <summary>Optional sort key attribute name.</summary>
    public string? RangeKeyName { get; set; }

    /// <summary>Sort key attribute type; required when <see cref="RangeKeyName"/> is set.</summary>
    public ScalarAttributeType? RangeKeyType { get; set; }

    /// <summary>
    /// Attribute types for keys that are not the table partition/sort key (typically GSI/LSI key attributes).
    /// When <see cref="IDynamoDbFixture.EnsureTablesExist"/> adds a missing index key attribute, it uses
    /// the type from this map when present; otherwise it defaults to <see cref="ScalarAttributeType.S"/>.
    /// </summary>
    public Dictionary<string, ScalarAttributeType> AttributeTypes { get; } = new(StringComparer.Ordinal);

    public List<LocalSecondaryIndex> LocalSecondaryIndexes { get; } = [];
    public List<GlobalSecondaryIndex> GlobalSecondaryIndexes { get; } = [];
}
