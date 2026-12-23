using Microsoft.Xrm.Sdk;

namespace DataverseQuery.QueryBuilder;

/// <summary>Implemented by the generated record for an inline projection.</summary>
/// <typeparam name="TEntity">Root proxy.</typeparam>
/// <typeparam name="TResult">Generated record.</typeparam>
public interface IQueryRow<TEntity, TResult>
    where TEntity : Entity
{
    static abstract TResult Create(ProjectionRow<TEntity> row);
}