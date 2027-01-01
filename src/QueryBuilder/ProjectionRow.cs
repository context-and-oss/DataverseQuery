using Microsoft.Xrm.Sdk;

namespace DataverseQuery.QueryBuilder;

/// <summary>One entity and its matching joined rows. Used by generated record factories.</summary>
/// <typeparam name="TEntity">The early-bound proxy at this level.</typeparam>
public sealed class ProjectionRow<TEntity>
    where TEntity : Entity
{
    private readonly IEnumerable<Entity> rows;
    private readonly ProjectionLink[] links;

    private ProjectionRow(Entity entity, IEnumerable<Entity> rows, ProjectionLink[] links)
    {
        Value = entity.ToEntity<TEntity>();
        this.rows = rows;
        this.links = links;
    }

    public TEntity Value { get; }

    public IEnumerable<ProjectionRow<TChild>> Children<TChild>(int index)
        where TChild : Entity
    {
        var link = links[index];
        var prefix = link.Alias + ".";
        var key = prefix + link.Key;

        // Group within this parent, not globally: sibling collection joins produce a cross product.
        foreach (var group in rows.GroupBy(row => row.GetAttributeValue<AliasedValue>(key)?.Value))
        {
            if (group.Key is not Guid id)
            {
                continue;
            }

            var child = new Entity(EntityMetadata.Name(typeof(TChild)), id);
            foreach (var pair in group.First().Attributes)
            {
                if (pair.Key.StartsWith(prefix, StringComparison.Ordinal) && pair.Value is AliasedValue attribute)
                {
                    child[attribute.AttributeLogicalName] = attribute.Value;
                }
            }

            yield return new ProjectionRow<TChild>(child, group, link.Children);
        }
    }

    internal static TResult[] Map<TResult>(EntityCollection results, ProjectionLink[] links, Func<ProjectionRow<TEntity>, TResult> project)
    {
        Guard.ThrowIfNull(results, nameof(results));
        if (links.Length == 0)
        {
            return results.Entities.Select(row => project(new ProjectionRow<TEntity>(row, Array.Empty<Entity>(), links))).ToArray();
        }

        return results.Entities.GroupBy(row => row.Id == Guid.Empty
                ? throw new InvalidOperationException("Joined projections require a root entity ID.") : row.Id)
            .Select(group => project(new ProjectionRow<TEntity>(group.First(), group, links))).ToArray();
    }
}