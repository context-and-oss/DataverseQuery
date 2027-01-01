using Microsoft.Xrm.Sdk;

namespace DataverseQuery.QueryBuilder
{
    public static class QueryExpressionBuilderExtensions
    {
        public static IReadOnlyCollection<TEntity> RetrieveAll<TEntity>(this IOrganizationService service, QueryExpressionBuilder<TEntity> builder)
            where TEntity : Entity, new()
        {
            Guard.ThrowIfNull(service, nameof(service));
            Guard.ThrowIfNull(builder, nameof(builder));
            var qe = builder.Build();
            var result = service.RetrieveMultiple(qe);
            return result.Entities.Select(e => e.ToEntity<TEntity>()).ToArray();
        }
    }
}