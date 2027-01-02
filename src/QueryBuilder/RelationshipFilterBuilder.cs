using System.Linq.Expressions;
using DataverseQuery.QueryBuilder.Interfaces;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace DataverseQuery.QueryBuilder
{
    /// <summary>Configures criteria without adding columns or projected relationships.</summary>
    /// <typeparam name="TEntity">The related entity type.</typeparam>
    public sealed class RelationshipFilterBuilder<TEntity>
        where TEntity : Entity
    {
        private readonly List<FilterExpression> filters = new();
        private readonly IAttributeNameResolver attributeNameResolver;
        private readonly IValueConverter valueConverter;

        internal RelationshipFilterBuilder(IAttributeNameResolver attributeNameResolver, IValueConverter valueConverter)
        {
            this.attributeNameResolver = attributeNameResolver;
            this.valueConverter = valueConverter;
        }

        internal FilterExpression GetCombinedFilter()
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

        public RelationshipFilterBuilder<TEntity> Where<TValue>(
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

        /// <summary>
        /// Adds a grouped set of filter conditions with the specified logical operator.
        /// </summary>
        /// <param name="logicalOperator">The logical operator to use within the group (And/Or).</param>
        /// <param name="configure">Action to configure the filter group.</param>
        /// <returns>This RelationshipFilterBuilder instance for method chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown when configure is null.</exception>
        public RelationshipFilterBuilder<TEntity> WhereGroup(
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
        /// <returns>This RelationshipFilterBuilder instance for method chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown when configure is null.</exception>
        public RelationshipFilterBuilder<TEntity> OrWhereGroup(Action<WhereGroupBuilder<TEntity>> configure)
            => WhereGroup(LogicalOperator.Or, configure);

        /// <summary>
        /// Adds an AND group of filter conditions.
        /// </summary>
        /// <param name="configure">Action to configure the filter group.</param>
        /// <returns>This RelationshipFilterBuilder instance for method chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown when configure is null.</exception>
        public RelationshipFilterBuilder<TEntity> AndWhereGroup(Action<WhereGroupBuilder<TEntity>> configure)
            => WhereGroup(LogicalOperator.And, configure);

        /// <summary>
        /// Adds multiple OR conditions to a single filter group.
        /// Convenience method for creating OR groups.
        /// </summary>
        /// <param name="configure">Action to configure the filter group.</param>
        /// <returns>This RelationshipFilterBuilder instance for method chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown when configure is null.</exception>
        public RelationshipFilterBuilder<TEntity> WhereAny(Action<WhereGroupBuilder<TEntity>> configure)
            => OrWhereGroup(configure);

        public RelationshipFilterBuilder<TEntity> WhereAny<TTarget>(
            Expression<Func<TEntity, IEnumerable<TTarget>>> navigation)
            where TTarget : Entity
            => AddRelationship(navigation, static _ => { }, JoinOperator.Any, negate: false);

        public RelationshipFilterBuilder<TEntity> WhereAny<TTarget>(
            Expression<Func<TEntity, IEnumerable<TTarget>>> navigation,
            Action<RelationshipFilterBuilder<TTarget>> configure)
            where TTarget : Entity
            => AddRelationship(navigation, configure, JoinOperator.Any, negate: false);

        public RelationshipFilterBuilder<TEntity> WhereNotAny<TTarget>(
            Expression<Func<TEntity, IEnumerable<TTarget>>> navigation)
            where TTarget : Entity
            => AddRelationship(navigation, static _ => { }, JoinOperator.NotAny, negate: false);

        public RelationshipFilterBuilder<TEntity> WhereNotAny<TTarget>(
            Expression<Func<TEntity, IEnumerable<TTarget>>> navigation,
            Action<RelationshipFilterBuilder<TTarget>> configure)
            where TTarget : Entity
            => AddRelationship(navigation, configure, JoinOperator.NotAny, negate: false);

        /// <summary>
        /// Adds multiple AND conditions to a single filter group.
        /// Convenience method for creating AND groups.
        /// </summary>
        /// <param name="configure">Action to configure the filter group.</param>
        /// <returns>This RelationshipFilterBuilder instance for method chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown when configure is null.</exception>
        public RelationshipFilterBuilder<TEntity> WhereAll(Action<WhereGroupBuilder<TEntity>> configure)
            => AndWhereGroup(configure);

        public RelationshipFilterBuilder<TEntity> WhereAll<TTarget>(
            Expression<Func<TEntity, IEnumerable<TTarget>>> navigation,
            Action<RelationshipFilterBuilder<TTarget>> configure)
            where TTarget : Entity
            => AddRelationship(navigation, configure, JoinOperator.NotAny, negate: true);

        public RelationshipFilterBuilder<TEntity> WhereNotAll<TTarget>(
            Expression<Func<TEntity, IEnumerable<TTarget>>> navigation,
            Action<RelationshipFilterBuilder<TTarget>> configure)
            where TTarget : Entity
            => AddRelationship(navigation, configure, JoinOperator.Any, negate: true);

        private RelationshipFilterBuilder<TEntity> AddRelationship<TTarget>(
            Expression<Func<TEntity, IEnumerable<TTarget>>> navigation,
            Action<RelationshipFilterBuilder<TTarget>> configure,
            JoinOperator join,
            bool negate)
            where TTarget : Entity
        {
            Guard.ThrowIfNull(navigation, nameof(navigation));
            configure = configure ?? throw new ArgumentNullException(nameof(configure));
            var relationship = EntityMetadata.Resolve(typeof(TEntity), typeof(TTarget), navigation, true);
            var child = new RelationshipFilterBuilder<TTarget>(attributeNameResolver, valueConverter);
            configure(child);
            var predicate = child.GetCombinedFilter();
            if (negate && predicate.Filters.Count == 0)
            {
                // An empty predicate matches every row; its complement must match none.
                predicate.AddCondition(EntityMetadata.Key(typeof(TTarget)), ConditionOperator.NotNull);
            }

            var (root, target) = relationship.CreateLinks(join);
            target.LinkCriteria = negate ? FilterNegation.Negate(predicate) : predicate;
            filters.Add(new FilterExpression { AnyAllFilterLinkEntity = root });
            return this;
        }

        private FilterExpression GetOrCreateAndFilter()
        {
            var andFilter = filters.LastOrDefault(f => f.FilterOperator == LogicalOperator.And && f.AnyAllFilterLinkEntity == null);
            if (andFilter == null)
            {
                andFilter = new FilterExpression(LogicalOperator.And);
                filters.Add(andFilter);
            }

            return andFilter;
        }
    }
}