using System.Linq.Expressions;
using System.Reflection;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Client;

namespace DataverseQuery.QueryBuilder;

internal static class EntityMetadata
{
    internal static string Name(Type type) => type.GetCustomAttribute<EntityLogicalNameAttribute>()?.LogicalName
        ?? type.GetField("EntityLogicalName")?.GetValue(null) as string ?? type.Name.ToLowerInvariant();

    internal static string Key(Type type) => type.GetProperty(nameof(Entity.Id))?.GetCustomAttribute<AttributeLogicalNameAttribute>()?.LogicalName
        ?? throw new InvalidOperationException($"Missing primary key metadata for {type.Name}.Id.");

    internal static Relationship Resolve(Type source, Type target, LambdaExpression navigation, bool collection)
    {
        if (navigation.Body is not MemberExpression { Member: PropertyInfo property } member
            || member.Expression != navigation.Parameters[0]
            || property.GetCustomAttribute<RelationshipSchemaNameAttribute>() is not { } relationship)
        {
            throw new ArgumentException("Select a direct relationship property.", nameof(navigation));
        }

        return new Relationship(source, target, property, relationship.SchemaName, collection);
    }

    internal static (string From, string To, string? Intersect) Join(Relationship relationship)
    {
        var source = relationship.SourceType;
        var target = relationship.TargetType;
        var property = relationship.Navigation;

        // XrmContext emits this attribute in the consumer's namespace.
        var metadata = property.CustomAttributes.SingleOrDefault(a => a.AttributeType.Name == "RelationshipMetadataAttribute");
        if (metadata != null)
        {
            var args = metadata.ConstructorArguments;
            if (args.Count < 4 || args[1].Value is not string { Length: > 0 } from
                || args[2].Value as string != Name(target) || args[3].Value is not string { Length: > 0 } to)
            {
                throw new NotSupportedException($"Invalid relationship metadata on {property.Name}.");
            }

            // XrmContext already orders the intersect columns relative to this navigation.
            if (relationship.IsCollection && args[0].Value as string == "ManyToMany")
            {
                var intersect = args.Count > 5 ? args[5].Value as string : null;
                if (string.IsNullOrWhiteSpace(intersect))
                {
                    throw new InvalidOperationException($"Missing IntersectEntityName for {relationship.RelationshipName}. Regenerate the proxies with XrmContext.");
                }

                return (from, to, intersect);
            }

            var expected = relationship.IsCollection ? "OneToMany" : "ManyToOne";
            if (args[0].Value as string != expected)
            {
                throw new NotSupportedException($"Unsupported relationship metadata on {property.Name}.");
            }

            return (from, to, null);
        }

        // Older proxies annotate the lookup only on the referencing side.
        var reference = relationship.IsCollection ? target.GetProperties().SingleOrDefault(p => p.PropertyType == source
            && p.GetCustomAttribute<RelationshipSchemaNameAttribute>()?.SchemaName == relationship.RelationshipName) : property;
        var lookup = reference?.GetCustomAttribute<AttributeLogicalNameAttribute>()?.LogicalName
            ?? throw new InvalidOperationException($"Cannot determine lookup for {relationship.RelationshipName}.");
        return relationship.IsCollection ? (Key(source), lookup, null) : (lookup, Key(target), null);
    }
}