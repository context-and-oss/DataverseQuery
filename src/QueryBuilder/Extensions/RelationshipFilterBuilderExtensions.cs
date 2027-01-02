using System.Linq.Expressions;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace DataverseQuery.QueryBuilder.Extensions
{
    public static class RelationshipFilterBuilderExtensions
    {
        public static RelationshipFilterBuilder<TEntity> WhereEqual<TEntity, TValue>(
            this RelationshipFilterBuilder<TEntity> builder,
            Expression<Func<TEntity, TValue>> fieldSelector,
            TValue value)
            where TEntity : Entity
        {
            Guard.ThrowIfNull(builder, nameof(builder));
            return builder.Where(fieldSelector, ConditionOperator.Equal, value);
        }

        public static RelationshipFilterBuilder<TEntity> WhereLike<TEntity>(
            this RelationshipFilterBuilder<TEntity> builder,
            Expression<Func<TEntity, string>> fieldSelector,
            string pattern)
            where TEntity : Entity
        {
            Guard.ThrowIfNull(builder, nameof(builder));
            return builder.Where(fieldSelector, ConditionOperator.Like, pattern);
        }

        public static RelationshipFilterBuilder<TEntity> WhereIn<TEntity, TValue>(
            this RelationshipFilterBuilder<TEntity> builder,
            Expression<Func<TEntity, TValue>> fieldSelector,
            params TValue[] values)
            where TEntity : Entity
        {
            Guard.ThrowIfNull(builder, nameof(builder));
            return builder.Where(fieldSelector, ConditionOperator.In, values);
        }

        public static RelationshipFilterBuilder<TEntity> WhereNotEqual<TEntity, TValue>(
            this RelationshipFilterBuilder<TEntity> builder,
            Expression<Func<TEntity, TValue>> fieldSelector,
            TValue value)
            where TEntity : Entity
        {
            Guard.ThrowIfNull(builder, nameof(builder));
            return builder.Where(fieldSelector, ConditionOperator.NotEqual, value);
        }

        public static RelationshipFilterBuilder<TEntity> WhereGreaterThan<TEntity, TValue>(
            this RelationshipFilterBuilder<TEntity> builder,
            Expression<Func<TEntity, TValue>> fieldSelector,
            TValue value)
            where TEntity : Entity
        {
            Guard.ThrowIfNull(builder, nameof(builder));
            return builder.Where(fieldSelector, ConditionOperator.GreaterThan, value);
        }

        public static RelationshipFilterBuilder<TEntity> WhereLessThan<TEntity, TValue>(
            this RelationshipFilterBuilder<TEntity> builder,
            Expression<Func<TEntity, TValue>> fieldSelector,
            TValue value)
            where TEntity : Entity
        {
            Guard.ThrowIfNull(builder, nameof(builder));
            return builder.Where(fieldSelector, ConditionOperator.LessThan, value);
        }

        public static RelationshipFilterBuilder<TEntity> WhereNull<TEntity, TValue>(
            this RelationshipFilterBuilder<TEntity> builder,
            Expression<Func<TEntity, TValue>> fieldSelector)
            where TEntity : Entity
        {
            Guard.ThrowIfNull(builder, nameof(builder));
            return builder.Where(fieldSelector, ConditionOperator.Null);
        }

        public static RelationshipFilterBuilder<TEntity> WhereNotNull<TEntity, TValue>(
            this RelationshipFilterBuilder<TEntity> builder,
            Expression<Func<TEntity, TValue>> fieldSelector)
            where TEntity : Entity
        {
            Guard.ThrowIfNull(builder, nameof(builder));
            return builder.Where(fieldSelector, ConditionOperator.NotNull);
        }
    }
}