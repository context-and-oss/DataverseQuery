using System.Linq.Expressions;
using System.Reflection;
using DataverseQuery.QueryBuilder.Interfaces;
using Microsoft.Xrm.Sdk;

namespace DataverseQuery.QueryBuilder.Services
{
    /// <summary>
    /// Default implementation of attribute name resolution.
    /// </summary>
    public sealed class AttributeNameResolver : IAttributeNameResolver
    {
        /// <summary>
        /// Gets the attribute name from a property selector expression.
        /// </summary>
        /// <typeparam name="TEntity">The entity type.</typeparam>
        /// <typeparam name="TValue">The value type of the property.</typeparam>
        /// <param name="fieldSelector">The lambda expression selecting the property.</param>
        /// <returns>The mapped logical name, falling back to the lowercase property name.</returns>
        public string? GetAttributeName<TEntity, TValue>(Expression<Func<TEntity, TValue>> fieldSelector)
            where TEntity : Entity
        {
            Guard.ThrowIfNull(fieldSelector, nameof(fieldSelector));

            var body = fieldSelector.Body is UnaryExpression { NodeType: ExpressionType.Convert } cast ? cast.Operand : fieldSelector.Body;
            if (body is not MemberExpression member || member.Expression != fieldSelector.Parameters[0]
                || member.Member.IsDefined(typeof(RelationshipSchemaNameAttribute)))
            {
                throw new ArgumentException("Select a direct column property.", nameof(fieldSelector));
            }

            // Expression trees can refer to Entity.Id rather than the annotated proxy override.
            var property = typeof(TEntity).GetProperty(member.Member.Name) ?? member.Member;
            return property.GetCustomAttribute<AttributeLogicalNameAttribute>()?.LogicalName ?? member.Member.Name.ToLowerInvariant();
        }
    }
}