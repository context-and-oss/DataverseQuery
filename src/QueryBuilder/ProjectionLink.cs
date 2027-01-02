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
            var (root, link) = expand.Relationship.CreateLinks(join);
            link.Columns = new ColumnSet(expand.Columns.Columns.ToArray()) { AllColumns = expand.Columns.AllColumns };
            link.LinkCriteria = expand.Criteria;
            links.Add(root);
            if (prefix == null)
            {
                AddLinks(link.LinkEntities, expand.Children, null);
                continue;
            }

            var alias = prefix + "_" + projections.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            link.EntityAlias = alias;
            var key = EntityMetadata.Key(expand.Relationship.TargetType);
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