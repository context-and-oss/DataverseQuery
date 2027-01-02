using System.Reflection;
using Microsoft.Xrm.Sdk.Query;

namespace DataverseQuery.QueryBuilder;

internal sealed record Relationship(
    Type SourceType,
    Type TargetType,
    PropertyInfo Navigation,
    string RelationshipName,
    bool IsCollection)
{
    internal (LinkEntity Root, LinkEntity Target) CreateLinks(JoinOperator join)
    {
        var (from, to, intersect) = EntityMetadata.Join(this);
        var source = EntityMetadata.Name(SourceType);
        var target = EntityMetadata.Name(TargetType);
        if (intersect == null)
        {
            var direct = new LinkEntity(source, target, from, to, join);
            return (direct, direct);
        }

        var bridge = new LinkEntity(source, intersect, EntityMetadata.Key(SourceType), from, join);
        var childJoin = join == JoinOperator.LeftOuter ? join : JoinOperator.Inner;
        var child = new LinkEntity(intersect, target, to, EntityMetadata.Key(TargetType), childJoin);
        bridge.LinkEntities.Add(child);
        return (bridge, child);
    }
}