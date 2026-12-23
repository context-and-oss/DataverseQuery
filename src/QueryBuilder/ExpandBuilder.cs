using System.Reflection;
using Microsoft.Xrm.Sdk.Query;

namespace DataverseQuery.QueryBuilder;

internal sealed record ExpandBuilder(
    Type SourceType,
    Type TargetType,
    PropertyInfo Navigation,
    string RelationshipName,
    bool IsCollection,
    ColumnSet Columns,
    FilterExpression Criteria,
    IReadOnlyList<ExpandBuilder> Children);