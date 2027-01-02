using System.Linq.Expressions;
using DataverseQuery.QueryBuilder.Interfaces;
using DataverseQuery.QueryBuilder.Services;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace DataverseQuery.QueryBuilder
{
    public sealed class QueryExpressionBuilder<TEntity>
        where TEntity : Entity
    {
        private readonly string entityLogicalName;
        private readonly List<string> columns = new();
        private readonly List<ExpandBuilder> expands = new();
        private readonly IAttributeNameResolver attributeNameResolver;
        private readonly RelationshipFilterBuilder<TEntity> criteria;
        private int? topCount;

        /// <summary>
        /// Initializes a new instance of the <see cref="QueryExpressionBuilder{TEntity}"/> class.
        /// </summary>
        public QueryExpressionBuilder()
            : this(new AttributeNameResolver(), new ValueConverter())
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="QueryExpressionBuilder{TEntity}"/> class with custom services.
        /// </summary>
        /// <param name="attributeNameResolver">The service for resolving attribute names from expressions.</param>
        /// <param name="valueConverter">The service for converting values for Dataverse queries.</param>
        /// <exception cref="ArgumentNullException">Thrown when any parameter is null.</exception>
        internal QueryExpressionBuilder(
            IAttributeNameResolver attributeNameResolver,
            IValueConverter valueConverter)
        {
            entityLogicalName = EntityMetadata.Name(typeof(TEntity));

            this.attributeNameResolver = attributeNameResolver ?? throw new ArgumentNullException(nameof(attributeNameResolver));
            Guard.ThrowIfNull(valueConverter, nameof(valueConverter));
            criteria = new RelationshipFilterBuilder<TEntity>(attributeNameResolver, valueConverter);
        }

        private ColumnSet GetColumns()
        {
            return columns.Count > 0
                ? new ColumnSet(columns.ToArray())
                : new ColumnSet(true);
        }

        public QueryExpressionBuilder<TEntity> Select(params Expression<Func<TEntity, object?>>[] selectors)
        {
            Guard.ThrowIfNull(selectors, nameof(selectors));

            foreach (var selector in selectors)
            {
                var name = attributeNameResolver.GetAttributeName<TEntity, object?>(selector);
                if (name is { Length: > 0 })
                {
                    columns.Add(name);
                }
            }

            return this;
        }

        public QueryExpressionBuilder<TEntity> Where<TValue>(
            Expression<Func<TEntity, TValue>> fieldSelector,
            ConditionOperator op,
            params TValue[] values)
        {
            criteria.Where(fieldSelector, op, values);
            return this;
        }

        public QueryExpressionBuilder<TEntity> Expand<TTarget>(
            Expression<Func<TEntity, IEnumerable<TTarget>>> navigation,
            Action<QueryExpressionBuilder<TTarget>> configure)
            where TTarget : Entity
        {
            Guard.ThrowIfNull(navigation, nameof(navigation));
            Guard.ThrowIfNull(configure, nameof(configure));

            return AddExpand(navigation, configure, true);
        }

        public QueryExpressionBuilder<TEntity> Expand<TTarget>(
            Expression<Func<TEntity, TTarget>> navigation,
            Action<QueryExpressionBuilder<TTarget>> configure)
            where TTarget : Entity
        {
            Guard.ThrowIfNull(navigation, nameof(navigation));
            Guard.ThrowIfNull(configure, nameof(configure));

            return AddExpand(navigation, configure, false);
        }

        public QueryExpressionBuilder<TEntity> Top(int count)
        {
            topCount = count;
            return this;
        }

        private QueryExpressionBuilder<TEntity> AddExpand<TTarget>(LambdaExpression navigation, Action<QueryExpressionBuilder<TTarget>> configure, bool collection)
            where TTarget : Entity
        {
            var relationship = EntityMetadata.Resolve(typeof(TEntity), typeof(TTarget), navigation, collection);
            var child = new QueryExpressionBuilder<TTarget>();
            configure(child);
            expands.Add(new ExpandBuilder(
                relationship,
                child.GetColumns(),
                child.criteria.GetCombinedFilter(),
                child.expands));
            return this;
        }

        public QueryExpression Build()
        {
            var query = CreateQuery();
            ProjectionLink.AddLinks(query.LinkEntities, expands, null);
            return query;
        }

        public ProjectedQuery<TResult> Build<TResult>()
            where TResult : IQueryRow<TEntity, TResult>
        {
            var query = CreateQuery();
            var links = ProjectionLink.AddLinks(query.LinkEntities, expands, "dq");
#if NETFRAMEWORK
            // .NET Framework cannot dispatch static abstract interface members. Bind once per query.
            var factory = (Func<ProjectionRow<TEntity>, TResult>)Delegate.CreateDelegate(
                typeof(Func<ProjectionRow<TEntity>, TResult>), typeof(TResult), "Create");
#else
            Func<ProjectionRow<TEntity>, TResult> factory = TResult.Create;
#endif
            return new ProjectedQuery<TResult>(query, results => ProjectionRow<TEntity>.Map(results, links, factory));
        }

        private QueryExpression CreateQuery() => new(entityLogicalName)
        {
            ColumnSet = GetColumns(),
            Criteria = criteria.GetCombinedFilter(),
            TopCount = topCount,
        };

        /// <summary>
        /// Adds a grouped set of filter conditions with the specified logical operator.
        /// </summary>
        /// <param name="logicalOperator">The logical operator to use within the group (And/Or).</param>
        /// <param name="configure">Action to configure the filter group.</param>
        /// <returns>This QueryExpressionBuilder instance for method chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown when configure is null.</exception>
        public QueryExpressionBuilder<TEntity> WhereGroup(
            LogicalOperator logicalOperator,
            Action<WhereGroupBuilder<TEntity>> configure)
        {
            criteria.WhereGroup(logicalOperator, configure);
            return this;
        }

        /// <summary>
        /// Adds an OR group of filter conditions.
        /// </summary>
        /// <param name="configure">Action to configure the filter group.</param>
        /// <returns>This QueryExpressionBuilder instance for method chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown when configure is null.</exception>
        public QueryExpressionBuilder<TEntity> OrWhereGroup(Action<WhereGroupBuilder<TEntity>> configure)
            => WhereGroup(LogicalOperator.Or, configure);

        /// <summary>
        /// Adds an AND group of filter conditions.
        /// </summary>
        /// <param name="configure">Action to configure the filter group.</param>
        /// <returns>This QueryExpressionBuilder instance for method chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown when configure is null.</exception>
        public QueryExpressionBuilder<TEntity> AndWhereGroup(Action<WhereGroupBuilder<TEntity>> configure)
            => WhereGroup(LogicalOperator.And, configure);

        /// <summary>
        /// Adds multiple OR conditions to a single filter group.
        /// Convenience method for creating OR groups.
        /// </summary>
        /// <param name="configure">Action to configure the filter group.</param>
        /// <returns>This QueryExpressionBuilder instance for method chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown when configure is null.</exception>
        public QueryExpressionBuilder<TEntity> WhereAny(Action<WhereGroupBuilder<TEntity>> configure)
            => OrWhereGroup(configure);

        public QueryExpressionBuilder<TEntity> WhereAny<TTarget>(
            Expression<Func<TEntity, IEnumerable<TTarget>>> navigation)
            where TTarget : Entity
        {
            criteria.WhereAny(navigation);
            return this;
        }

        public QueryExpressionBuilder<TEntity> WhereAny<TTarget>(
            Expression<Func<TEntity, IEnumerable<TTarget>>> navigation,
            Action<RelationshipFilterBuilder<TTarget>> configure)
            where TTarget : Entity
        {
            criteria.WhereAny(navigation, configure);
            return this;
        }

        public QueryExpressionBuilder<TEntity> WhereNotAny<TTarget>(
            Expression<Func<TEntity, IEnumerable<TTarget>>> navigation)
            where TTarget : Entity
        {
            criteria.WhereNotAny(navigation);
            return this;
        }

        public QueryExpressionBuilder<TEntity> WhereNotAny<TTarget>(
            Expression<Func<TEntity, IEnumerable<TTarget>>> navigation,
            Action<RelationshipFilterBuilder<TTarget>> configure)
            where TTarget : Entity
        {
            criteria.WhereNotAny(navigation, configure);
            return this;
        }

        /// <summary>
        /// Adds multiple AND conditions to a single filter group.
        /// Convenience method for creating AND groups.
        /// </summary>
        /// <param name="configure">Action to configure the filter group.</param>
        /// <returns>This QueryExpressionBuilder instance for method chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown when configure is null.</exception>
        public QueryExpressionBuilder<TEntity> WhereAll(Action<WhereGroupBuilder<TEntity>> configure)
            => AndWhereGroup(configure);

        public QueryExpressionBuilder<TEntity> WhereAll<TTarget>(
            Expression<Func<TEntity, IEnumerable<TTarget>>> navigation,
            Action<RelationshipFilterBuilder<TTarget>> configure)
            where TTarget : Entity
        {
            criteria.WhereAll(navigation, configure);
            return this;
        }

        public QueryExpressionBuilder<TEntity> WhereNotAll<TTarget>(
            Expression<Func<TEntity, IEnumerable<TTarget>>> navigation,
            Action<RelationshipFilterBuilder<TTarget>> configure)
            where TTarget : Entity
        {
            criteria.WhereNotAll(navigation, configure);
            return this;
        }
    }
}