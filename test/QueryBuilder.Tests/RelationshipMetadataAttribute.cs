namespace DataverseQuery.Tests;

// Matches the attribute emitted into the proxy namespace by XrmContext.
[AttributeUsage(AttributeTargets.Property)]
internal sealed class RelationshipMetadataAttribute(string relationshipType, string thisEntityAttribute, string relatedEntity, string relatedEntityAttribute, string thisEntityRole, string? intersectEntityName = null) : Attribute
{
    public string RelationshipType { get; } = relationshipType;

    public string ThisEntityAttribute { get; } = thisEntityAttribute;

    public string RelatedEntity { get; } = relatedEntity;

    public string RelatedEntityAttribute { get; } = relatedEntityAttribute;

    public string ThisEntityRole { get; } = thisEntityRole;

    public string? IntersectEntityName { get; } = intersectEntityName;
}