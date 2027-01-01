using System.Linq.Expressions;
using System.Reflection;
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
        private readonly List<FilterExpression> filters = new();
        private readonly List<ExpandBuilder> expands = new();
        private readonly IAttributeNameResolver attributeNameResolver;
        private readonly IValueConverter valueConverter;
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
            this.valueConverter = valueConverter ?? throw new ArgumentNullException(nameof(valueConverter));
        }

        private ColumnSet GetColumns()
        {
            return columns.Count > 0
                ? new ColumnSet(columns.ToArray())
                : new ColumnSet(true);
        }

        private FilterExpression GetCombinedFilter()
        {
            if (filters.Count == 0)
                return new FilterExpression();

            var filter = new FilterExpression(LogicalOperator.And);
            foreach (var f in filters)
            {
                filter.AddFilter(f);
            }

            return filter;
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
            Guard.ThrowIfNull(fieldSelector, nameof(fieldSelector));
            Guard.ThrowIfNull(values, nameof(values));

            var name = attributeNameResolver.GetAttributeName(fieldSelector);
            if (name is { Length: > 0 })
            {
                var andFilter = GetOrCreateAndFilter();
                var primitiveValues = valueConverter.ConvertValues(values);
                andFilter.AddCondition(name, op, primitiveValues);
            }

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
            if (navigation.Body is not MemberExpression { Member: PropertyInfo property } member
                || member.Expression != navigation.Parameters[0]
                || property.GetCustomAttribute<RelationshipSchemaNameAttribute>() is not { } relationship)
            {
                throw new ArgumentException("Select a direct relationship property.", nameof(navigation));
            }

            var child = new QueryExpressionBuilder<TTarget>();
            configure(child);
            expands.Add(new ExpandBuilder(
                typeof(TEntity),
                typeof(TTarget),
                property,
                relationship.SchemaName,
                collection,
                child.GetColumns(),
                child.GetCombinedFilter(),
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
            Criteria = GetCombinedFilter(),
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
            Guard.ThrowIfNull(configure, nameof(configure));

            var groupBuilder = new WhereGroupBuilder<TEntity>(attributeNameResolver, valueConverter);
            configure(groupBuilder);

            if (groupBuilder.HasConditions)
            {
                var groupFilter = new FilterExpression(logicalOperator);
                foreach (var condition in groupBuilder.GetConditions())
                {
                    groupFilter.AddCondition(condition);
                }

                filters.Add(groupFilter);
            }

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

        /// <summary>
        /// Adds multiple AND conditions to a single filter group.
        /// Convenience method for creating AND groups.
        /// </summary>
        /// <param name="configure">Action to configure the filter group.</param>
        /// <returns>This QueryExpressionBuilder instance for method chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown when configure is null.</exception>
        public QueryExpressionBuilder<TEntity> WhereAll(Action<WhereGroupBuilder<TEntity>> configure)
            => AndWhereGroup(configure);

        private FilterExpression GetOrCreateAndFilter()
        {
            var andFilter = filters.LastOrDefault(f => f.FilterOperator == LogicalOperator.And);
            if (andFilter == null)
            {
                andFilter = new FilterExpression(LogicalOperator.And);
                filters.Add(andFilter);
            }

            return andFilter;
        }
    }
}