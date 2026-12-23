using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace DataverseQuery.QueryBuilder;

internal sealed record ProjectionLink(string Alias, string Key, ProjectionLink[] Children)
{
    internal static ProjectionLink[] AddLinks(
        DataCollection<LinkEntity> links,
        IReadOnlyList<ExpandBuilder> expands,
        string? prefix)
    {
        var projections = new List<ProjectionLink>();
        foreach (var expand in expands)
        {
            var join = prefix == null ? JoinOperator.Inner : JoinOperator.LeftOuter;
            var (from, to, intersect) = EntityMetadata.Join(expand);
            var source = EntityMetadata.Name(expand.SourceType);
            var target = EntityMetadata.Name(expand.TargetType);
            var destination = links;
            if (intersect != null)
            {
                // The bridge contributes no projected fields or extra level in the result shape.
                var bridge = new LinkEntity(source, intersect, EntityMetadata.Key(expand.SourceType), from, join);
                links.Add(bridge);
                destination = bridge.LinkEntities;
                source = intersect;
                from = to;
                to = EntityMetadata.Key(expand.TargetType);
            }

            var link = new LinkEntity(source, target, from, to, join)
            {
                Columns = new ColumnSet(expand.Columns.Columns.ToArray()) { AllColumns = expand.Columns.AllColumns },
                LinkCriteria = expand.Criteria,
            };
            destination.Add(link);
            if (prefix == null)
            {
                AddLinks(link.LinkEntities, expand.Children, null);
                continue;
            }

            var alias = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{prefix}_{projections.Count}");
            link.EntityAlias = alias;
            var key = EntityMetadata.Key(expand.TargetType);
            if (!link.Columns.AllColumns && !link.Columns.Columns.Contains(key, StringComparer.Ordinal))
            {
                link.Columns.AddColumn(key);
            }

            var children = AddLinks(link.LinkEntities, expand.Children, alias);
            projections.Add(new ProjectionLink(alias, key, children));
        }

        return projections.ToArray();
    }
}