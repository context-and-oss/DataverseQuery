using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace DataverseQuery.QueryBuilder;

public sealed record ProjectedQuery<TResult>(QueryExpression Query, Func<EntityCollection, IReadOnlyList<TResult>> Mapper);