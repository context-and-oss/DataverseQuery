using DataverseQuery.QueryBuilder;
using DataverseQuery.QueryBuilder.Extensions;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using SharedContext;

namespace DataverseQuery.Tests;

/// <summary>Tests qualification independently from projection.</summary>
public partial class RelationshipFilterTests
{
    [Fact]
    public void SameRelationship_FiltersIndependentlyWithoutProjecting()
    {
        var (query, map) = new QueryExpressionBuilder<Account>()
            .WhereAny(a => a.contact_customer_accounts, c => c.WhereNotNull(x => x.EMailAddress1))
            .WhereNotAny(a => a.contact_customer_accounts, c => c.WhereLike(x => x.LastName, "A%"))
            .Where(a => a.Name, ConditionOperator.NotNull)
            .Select(a => a.Name)
            .Build<AccountLabel>();

        Assert.Empty(query.LinkEntities);
        Assert.Equal("name", Assert.Single(query.ColumnSet.Columns));
        Assert.Equal(3, query.Criteria.Filters.Count);
        var any = query.Criteria.Filters[0].AnyAllFilterLinkEntity;
        Assert.Equal(JoinOperator.Any, any.JoinOperator);
        Assert.Equal("accountid", any.LinkFromAttributeName);
        Assert.Equal("parentcustomerid", any.LinkToAttributeName);
        Assert.Empty(any.Columns.Columns);
        Assert.Equal("emailaddress1", Assert.Single(Assert.Single(any.LinkCriteria.Filters).Conditions).AttributeName);
        Assert.Equal(JoinOperator.NotAny, query.Criteria.Filters[1].AnyAllFilterLinkEntity.JoinOperator);
        Assert.Equal("name", Assert.Single(query.Criteria.Filters[2].Conditions).AttributeName);
        var row = Assert.Single(map(new EntityCollection { Entities = { new Entity("account") { ["name"] = "Example" } } }));
        Assert.Equal("Example", row.Name);
        Assert.Equal(nameof(row.Name), Assert.Single(typeof(AccountLabel).GetProperties()).Name);
    }

    [Fact]
    public void NestedExistence_ComposesWithExpandAndGroups()
    {
        var plan = new QueryExpressionBuilder<Account>()
            .WhereAny(a => a.contact_customer_accounts, c => c
                .WhereAny(g => g.WhereEqual(x => x.FirstName, "A").WhereNull(x => x.LastName))
                .WhereNotAny(x => x.account_primary_contact))
            .WhereAll(g => g.WhereNotNull(a => a.Name))
            .Select(a => a.Name)
            .Expand(a => a.account_primary_contact, c => c.Select(x => x.LastName))
            .Build<DirectoryEntry>();

        var filters = plan.Query.Criteria.Filters[0].AnyAllFilterLinkEntity.LinkCriteria.Filters;
        Assert.Equal(LogicalOperator.Or, filters[0].FilterOperator);
        Assert.Equal(JoinOperator.NotAny, filters[1].AnyAllFilterLinkEntity.JoinOperator);
        Assert.Equal("primarycontactid", Assert.Single(plan.Query.LinkEntities).LinkFromAttributeName);
        Assert.Equal(2, typeof(DirectoryEntry).GetProperties().Length);
    }

    [Fact]
    public void All_NegatesCompoundPredicateIncludingNullsAndNestedExistence()
    {
        var query = new QueryExpressionBuilder<Account>()
            .WhereAny(a => a.contact_customer_accounts)
            .WhereAll(a => a.contact_customer_accounts, c => c
                .WhereGroup(LogicalOperator.Or, g => g.WhereEqual(x => x.FirstName, "A").WhereNull(x => x.LastName))
                .WhereNotAny(x => x.account_primary_contact))
            .Build();

        Assert.Equal(JoinOperator.Any, query.Criteria.Filters[0].AnyAllFilterLinkEntity.JoinOperator);
        var all = query.Criteria.Filters[1].AnyAllFilterLinkEntity;
        Assert.Equal(JoinOperator.NotAny, all.JoinOperator);
        Assert.Equal(LogicalOperator.Or, all.LinkCriteria.FilterOperator);
        var group = all.LinkCriteria.Filters[0];
        Assert.Equal(LogicalOperator.And, group.FilterOperator);
        Assert.Equal(LogicalOperator.Or, group.Filters[0].FilterOperator);
        Assert.Equal(ConditionOperator.NotEqual, group.Filters[0].Conditions[0].Operator);
        Assert.Equal(ConditionOperator.Null, group.Filters[0].Conditions[1].Operator);
        Assert.Equal(ConditionOperator.NotNull, Assert.Single(group.Filters[1].Conditions).Operator);
        Assert.Equal(JoinOperator.Any, all.LinkCriteria.Filters[1].AnyAllFilterLinkEntity.JoinOperator);
    }

    [Fact]
    public void NotAll_EmptyPredicateCannotHaveCounterexamples()
    {
        var query = new QueryExpressionBuilder<Account>()
            .WhereNotAll(a => a.contact_customer_accounts, _ => { })
            .Build();
        var link = Assert.Single(query.Criteria.Filters).AnyAllFilterLinkEntity;
        Assert.Equal(JoinOperator.Any, link.JoinOperator);
        var impossible = Assert.Single(Assert.Single(link.LinkCriteria.Filters).Conditions);
        Assert.Equal("contactid", impossible.AttributeName);
        Assert.Equal(ConditionOperator.Null, impossible.Operator);
    }

    [Fact]
    public void All_InvertsMembershipAndPreservesValues()
    {
        var query = new QueryExpressionBuilder<Account>()
            .WhereAll(a => a.contact_customer_accounts, c => c.WhereIn(x => x.FirstName, "A", "B"))
            .Build();
        var link = Assert.Single(query.Criteria.Filters).AnyAllFilterLinkEntity;
        var failure = Assert.Single(Assert.Single(link.LinkCriteria.Filters).Filters);
        Assert.Equal(ConditionOperator.NotIn, failure.Conditions[0].Operator);
        Assert.Equal(new object[] { "A", "B" }, failure.Conditions[0].Values);
        Assert.Equal(ConditionOperator.Null, failure.Conditions[1].Operator);
    }

    [Fact]
    public void UnsafeNegation_ThrowsDuringConfiguration()
    {
        var error = Assert.Throws<NotSupportedException>(() => new QueryExpressionBuilder<Account>()
            .WhereNotAll(a => a.contact_customer_accounts, c => c.Where(x => x.CreatedOn, ConditionOperator.Today)));
        Assert.Contains("Today", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ManyToMany_NotAllTestsOnlyTheRelatedUser()
    {
        var plan = new QueryExpressionBuilder<Team>()
            .WhereNotAll(t => t.Members, users => users.Where(u => u.IsDisabled, ConditionOperator.Equal, false))
            .Select(t => t.Name)
            .Build<TeamLabel>();
        Assert.Empty(plan.Query.LinkEntities);
        Assert.Equal("name", Assert.Single(plan.Query.ColumnSet.Columns));
        Assert.Equal("Name", Assert.Single(typeof(TeamLabel).GetProperties()).Name);
        var bridge = Assert.Single(plan.Query.Criteria.Filters).AnyAllFilterLinkEntity;
        Assert.Equal(JoinOperator.Any, bridge.JoinOperator);
        Assert.Equal("teammembership", bridge.LinkToEntityName);
        Assert.Equal("teamid", bridge.LinkToAttributeName);
        Assert.Empty(bridge.Columns.Columns);
        var user = Assert.Single(bridge.LinkEntities);
        Assert.Equal(JoinOperator.Inner, user.JoinOperator);
        Assert.Equal("systemuserid", user.LinkFromAttributeName);
        Assert.Equal("systemuser", user.LinkToEntityName);
        Assert.Empty(user.Columns.Columns);
        var failure = Assert.Single(Assert.Single(user.LinkCriteria.Filters).Filters);
        Assert.Equal(ConditionOperator.NotEqual, failure.Conditions[0].Operator);
        Assert.False((bool)Assert.Single(failure.Conditions[0].Values));
        Assert.Equal(ConditionOperator.Null, failure.Conditions[1].Operator);
    }

    [DataverseFact]
    public void LiveMembershipFilters_MatchLinqWithoutDuplicateParents()
    {
        using var client = new Microsoft.PowerPlatform.Dataverse.Client.ServiceClient(Environment.GetEnvironmentVariable("DATAVERSEQUERY_TEST_CONNECTION"));
        CheckMembership(client.RetrieveMultiple);
    }

    private static void CheckMembership(Func<QueryExpression, EntityCollection> retrieve)
    {
        var sample = retrieve(new QueryExpression("team") { TopCount = 50 }).Entities.Select(t => t.Id).ToArray();
        Assert.NotEmpty(sample);
        QueryExpressionBuilder<Team> Teams() => new QueryExpressionBuilder<Team>()
            .Select(t => t.Name).Where(t => t.Id, ConditionOperator.In, sample);

        var baseline = Teams().Build();
        var bridge = baseline.AddLink("teammembership", "teamid", "teamid", JoinOperator.LeftOuter);
        var user = new LinkEntity("teammembership", "systemuser", "systemuserid", "systemuserid", JoinOperator.LeftOuter);
        bridge.LinkEntities.Add(user);
        user.EntityAlias = "member";
        user.Columns.AddColumns("systemuserid", "isdisabled");
        var rows = retrieve(baseline);
        Assert.False(rows.MoreRecords);
        var members = rows.Entities.Where(r => r.Contains("member.systemuserid"))
            .ToLookup(r => r.Id, r => r.GetAttributeValue<AliasedValue>("member.isdisabled")?.Value is bool disabled && !disabled);
        Assert.NotEmpty(members);

        void Check(QueryExpressionBuilder<Team> builder, Func<IEnumerable<bool>, bool> qualifies)
        {
            var actual = retrieve(builder.Build()).Entities.Select(t => t.Id).OrderBy(id => id);
            Assert.Equal(sample.Where(id => qualifies(members[id])).OrderBy(id => id), actual);
        }

        // Exercise both uniform cases even when all nonempty teams have mixed membership.
        Check(Teams().WhereAll(t => t.Members, u => u.WhereNotNull(x => x.Id)), _ => true);
        Check(Teams().WhereAll(t => t.Members, u => u.WhereNull(x => x.Id)), enabled => !enabled.Any());
        Check(Teams().WhereAny(t => t.Members), enabled => enabled.Any());
        Check(Teams().WhereNotAny(t => t.Members), enabled => !enabled.Any());
        Check(Teams().WhereAny(t => t.Members, u => u.Where(x => x.IsDisabled, ConditionOperator.Equal, false)), enabled => enabled.Any(x => x));
        Check(Teams().WhereNotAny(t => t.Members, u => u.Where(x => x.IsDisabled, ConditionOperator.Equal, false)), enabled => !enabled.Any(x => x));
        Check(Teams().WhereAll(t => t.Members, u => u.Where(x => x.IsDisabled, ConditionOperator.Equal, false)), enabled => enabled.All(x => x));
        Check(Teams().WhereNotAll(t => t.Members, u => u.Where(x => x.IsDisabled, ConditionOperator.Equal, false)), enabled => !enabled.All(x => x));
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812", Justification = "Used only as expression tree metadata.")]
    [Microsoft.Xrm.Sdk.Client.EntityLogicalName("team")]
    private sealed class Team : Entity
    {
        [AttributeLogicalName("teamid")]
        public override Guid Id
        {
            get => base.Id;
            set => base.Id = value;
        }

        [AttributeLogicalName("name")]
        public string Name { get; set; }

        [RelationshipSchemaName("teammembership_association")]
        [RelationshipMetadata("ManyToMany", "teamid", "systemuser", "systemuserid", "Entity1", "teammembership")]
        public IEnumerable<SystemUser> Members { get; set; }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812", Justification = "Used only as expression tree metadata.")]
    [Microsoft.Xrm.Sdk.Client.EntityLogicalName("systemuser")]
    private sealed class SystemUser : Entity
    {
        [AttributeLogicalName("systemuserid")]
        public override Guid Id
        {
            get => base.Id;
            set => base.Id = value;
        }

        [AttributeLogicalName("isdisabled")]
        public bool? IsDisabled { get; set; }
    }
}