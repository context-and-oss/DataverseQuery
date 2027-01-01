using Microsoft.Xrm.Sdk;

namespace DataverseQuery.QueryBuilder;

/// <summary>Implemented by the generated record for an inline projection.</summary>
/// <typeparam name="TEntity">Root proxy.</typeparam>
/// <typeparam name="TResult">Generated record.</typeparam>
#if NETFRAMEWORK
#pragma warning disable CA1040, S2326 // Marker constraint ties the generated result to its root proxy.
#endif
public interface IQueryRow<TEntity, TResult>
    where TEntity : Entity
{
#if !NETFRAMEWORK
    static abstract TResult Create(ProjectionRow<TEntity> row);
#endif
}