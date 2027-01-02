using Microsoft.Xrm.Sdk.Query;

namespace DataverseQuery.QueryBuilder;

internal sealed record ExpandBuilder(
    Relationship Relationship,
    ColumnSet Columns,
    FilterExpression Criteria,
    IReadOnlyList<ExpandBuilder> Children);