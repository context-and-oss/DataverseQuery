using Microsoft.Xrm.Sdk.Query;

namespace DataverseQuery.QueryBuilder;

internal static class FilterNegation
{
    // Each relationship is isolated in its own filter. Negate existence, not the inner predicate.
    internal static FilterExpression Negate(FilterExpression predicate)
    {
        if (predicate.AnyAllFilterLinkEntity is { } link)
        {
            link.JoinOperator = link.JoinOperator == JoinOperator.Any ? JoinOperator.NotAny : JoinOperator.Any;
            return predicate;
        }

        var result = new FilterExpression(predicate.FilterOperator == LogicalOperator.And ? LogicalOperator.Or : LogicalOperator.And);
        foreach (var group in predicate.Filters)
        {
            result.AddFilter(Negate(group));
        }

        foreach (var condition in predicate.Conditions)
        {
            result.AddFilter(Negate(condition));
        }

        return result;
    }

    private static FilterExpression Negate(ConditionExpression condition)
    {
        var inverse = condition.Operator switch
        {
            ConditionOperator.Null => ConditionOperator.NotNull,
            ConditionOperator.NotNull => ConditionOperator.Null,
            ConditionOperator.Equal => ConditionOperator.NotEqual,
            ConditionOperator.NotEqual => ConditionOperator.Equal,
            ConditionOperator.In => ConditionOperator.NotIn,
            ConditionOperator.NotIn => ConditionOperator.In,
            ConditionOperator.Like => ConditionOperator.NotLike,
            ConditionOperator.NotLike => ConditionOperator.Like,
            ConditionOperator.GreaterThan => ConditionOperator.LessEqual,
            ConditionOperator.LessEqual => ConditionOperator.GreaterThan,
            ConditionOperator.LessThan => ConditionOperator.GreaterEqual,
            ConditionOperator.GreaterEqual => ConditionOperator.LessThan,
            ConditionOperator.Between => ConditionOperator.NotBetween,
            ConditionOperator.NotBetween => ConditionOperator.Between,
            ConditionOperator.BeginsWith => ConditionOperator.DoesNotBeginWith,
            ConditionOperator.DoesNotBeginWith => ConditionOperator.BeginsWith,
            ConditionOperator.EndsWith => ConditionOperator.DoesNotEndWith,
            ConditionOperator.DoesNotEndWith => ConditionOperator.EndsWith,
            _ => throw new NotSupportedException($"Cannot safely negate {condition.Operator} on {condition.AttributeName} for WhereAll or WhereNotAll."),
        };

        var result = new FilterExpression(LogicalOperator.Or);
        result.AddCondition(condition.AttributeName, inverse, condition.Values.ToArray());

        // SQL comparisons do not match null, even when the comparison operator is inverted.
        if (inverse is not (ConditionOperator.Null or ConditionOperator.NotNull))
        {
            result.AddCondition(condition.AttributeName, ConditionOperator.Null);
        }

        return result;
    }
}