using DataverseQuery.QueryBuilder;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using SharedContext;

namespace DataverseQuery.Tests;

/// <summary>Exercises the generated query API against early-bound proxies.</summary>
public partial class ProjectionTests
{
    [Fact]
    public void FlatQuery_UsesLogicalNamesAndOnlyExposesTheSelectedProperty()
    {
        var pattern = "A%";
        var plan = new QueryExpressionBuilder<Account>()
            .Where(a => a.PrimaryNameField, ConditionOperator.Like, pattern)
            .Select(a => a.PrimaryNameField)
            .Build<TitlesRow>();
        Assert.Equal("name", Assert.Single(plan.Query.ColumnSet.Columns));
        var condition = Assert.Single(Assert.Single(plan.Query.Criteria.Filters).Conditions);
        Assert.Equal("name", condition.AttributeName);
        Assert.Equal("A%", Assert.Single(condition.Values));
        Assert.Empty(plan.Mapper(new EntityCollection()));
        var results = new EntityCollection { Entities = { new Entity("account") { ["name"] = "ABC" } } };
        TitlesRow title = Assert.Single(plan.Mapper(results));
        Assert.Equal("ABC", title.PrimaryNameField);
        Assert.Equal(nameof(title.PrimaryNameField), Assert.Single(typeof(TitlesRow).GetProperties()).Name);
    }

    [Fact]
    public void Metadata_DeterminesBothJoinDirectionsWithoutReverseNavigation()
    {
        var query = new QueryExpressionBuilder<CustomTable>()
            .Expand(x => x.Children, b => b.Select(c => c.Name))
            .Expand(x => x.Owner, b => b.Select(c => c.Name))
            .Build();
        var children = query.LinkEntities[0];
        Assert.Equal("custom_table", children.LinkFromEntityName);
        Assert.Equal("custom_key", children.LinkFromAttributeName);
        Assert.Equal("account", children.LinkToEntityName);
        Assert.Equal("custom_parent", children.LinkToAttributeName);
        var owner = query.LinkEntities[1];
        Assert.Equal("custom_owner", owner.LinkFromAttributeName);
        Assert.Equal("accountid", owner.LinkToAttributeName);
    }

    [Fact]
    public void InvalidSelectors_DoNotSilentlyRequestAllColumns()
    {
        var builder = new QueryExpressionBuilder<Account>();
        Assert.Throws<ArgumentException>(() => builder.Select(a => a.Name.Length));
        Assert.Throws<ArgumentException>(() => builder.Select(a => a.account_primary_contact));
    }

    [Fact]
    public void GeneratedQuery_MapsJoinedRowsByParentAndChildIdentity()
    {
        var (query, map) = new QueryExpressionBuilder<Account>()
            .Select(a => a.Name, a => a.Revenue, a => a.StateCode)
            .Expand(a => a.account_primary_contact, b => b.Select(c => c.FirstName))
            .Expand(a => a.contact_customer_accounts, b => b.Select(c => c.LastName)
                .Expand(c => c.contact_customer_accounts, parent => parent.Select(p => p.Name)))
            .Top(10)
            .Build<AccountsRow>();
        Assert.Equal(10, query.TopCount);
        var primary = query.LinkEntities[0];
        var contacts = query.LinkEntities[1];
        var parent = Assert.Single(contacts.LinkEntities);
        Assert.Equal(JoinOperator.LeftOuter, contacts.JoinOperator);
        Assert.Equal("primarycontactid", primary.LinkFromAttributeName);
        Assert.Equal("contactid", primary.LinkToAttributeName);
        Assert.Equal("accountid", contacts.LinkFromAttributeName);
        Assert.Equal("parentcustomerid", contacts.LinkToAttributeName);
        Assert.Contains("contactid", contacts.Columns.Columns);
        Assert.NotEqual(primary.EntityAlias, contacts.EntityAlias);
        var id = Guid.NewGuid();
        var primaryId = Guid.NewGuid();
        Entity Joined(Guid contactId) => new Entity("account", id)
        {
            ["name"] = "Example",
            ["revenue"] = new Money(20m),
            ["statecode"] = new OptionSetValue((int)AccountState.Aktiv),
            [primary.EntityAlias + ".contactid"] = new AliasedValue("contact", "contactid", primaryId),
            [primary.EntityAlias + ".firstname"] = new AliasedValue("contact", "firstname", "Alex"),
            [contacts.EntityAlias + ".contactid"] = new AliasedValue("contact", "contactid", contactId),
            [contacts.EntityAlias + ".lastname"] = new AliasedValue("contact", "lastname", "Lee"),
            [parent.EntityAlias + ".accountid"] = new AliasedValue("account", "accountid", id),
            [parent.EntityAlias + ".name"] = new AliasedValue("account", "name", "Example"),
        };

        var first = Guid.NewGuid();
        var rows = map(new EntityCollection { Entities = { Joined(first), Joined(first), Joined(Guid.NewGuid()), new Entity("account", Guid.NewGuid()) } });
        Assert.Equal(2, rows.Count);
        CheckAccount(rows[0]);
        Assert.Null(rows[1].account_primary_contact);
        Assert.Empty(rows[1].contact_customer_accounts);
        Assert.Null(rows[1].Revenue);
    }

    [Fact]
    public void ManyToMany_UsesGeneratedIntersectAndProjectsOnlyTargets()
    {
        var (query, map) = new QueryExpressionBuilder<CustomTable>()
            .Select(x => x.Id)
            .Expand(x => x.Members, b => b.Select(a => a.Name)
                .Where(a => a.Name, ConditionOperator.NotNull)
                .Expand(a => a.account_primary_contact, c => c.Select(p => p.FirstName)))
            .Build<MembershipRow>();

        Assert.Equal("custom_key", Assert.Single(query.ColumnSet.Columns));
        var bridge = Assert.Single(query.LinkEntities);
        Assert.Equal("bridge", bridge.LinkToEntityName);
        Assert.Equal("custom_key", bridge.LinkFromAttributeName);
        Assert.Equal("source_fk", bridge.LinkToAttributeName);
        Assert.Equal(JoinOperator.LeftOuter, bridge.JoinOperator);
        Assert.Empty(bridge.Columns.Columns);
        var target = Assert.Single(bridge.LinkEntities);
        Assert.Equal("bridge", target.LinkFromEntityName);
        Assert.Equal("member_fk", target.LinkFromAttributeName);
        Assert.Equal("accountid", target.LinkToAttributeName);
        Assert.Equal(JoinOperator.LeftOuter, target.JoinOperator);
        Assert.Single(target.LinkCriteria.Filters);
        var contact = Assert.Single(target.LinkEntities);
        var id = Guid.NewGuid();
        var joined = new Entity("custom_table", id)
        {
            [target.EntityAlias + ".accountid"] = new AliasedValue("account", "accountid", Guid.NewGuid()),
            [target.EntityAlias + ".name"] = new AliasedValue("account", "name", "Member"),
            [contact.EntityAlias + ".contactid"] = new AliasedValue("contact", "contactid", Guid.NewGuid()),
            [contact.EntityAlias + ".firstname"] = new AliasedValue("contact", "firstname", "Alex"),
        };
        var rows = map(new EntityCollection { Entities = { joined, joined, new Entity("custom_table", Guid.NewGuid()) } });
        Assert.Equal(id, rows[0].Id);
        var member = Assert.Single(rows[0].Members);
        Assert.Equal("Member", member.Name);
        Assert.Equal("Alex", member.account_primary_contact.FirstName);
        Assert.Empty(rows[1].Members);
    }

    [Fact]
    public void ManyToMany_UsesReverseNavigationColumnsForPlainQuery()
    {
        var query = new QueryExpressionBuilder<Member>()
            .Expand(x => x.Tables, b => b.Select(a => a.Id))
            .Build();
        var bridge = Assert.Single(query.LinkEntities);
        Assert.Equal("bridge", bridge.LinkToEntityName);
        Assert.Equal("accountid", bridge.LinkFromAttributeName);
        Assert.Equal("member_fk", bridge.LinkToAttributeName);
        var target = Assert.Single(bridge.LinkEntities);
        Assert.Equal("source_fk", target.LinkFromAttributeName);
        Assert.Equal("custom_key", target.LinkToAttributeName);
        Assert.Equal("custom_key", Assert.Single(target.Columns.Columns));
    }

    [Fact]
    public void ManyToMany_MissingIntersectFailsRatherThanGuessing()
    {
        var builder = new QueryExpressionBuilder<CustomTable>().Expand(x => x.MissingMetadata, b => b.Select(a => a.Id));
        var error = Assert.Throws<InvalidOperationException>(() => builder.Build());
        Assert.Contains("IntersectEntityName", error.Message, StringComparison.Ordinal);
    }

    private static void CheckAccount(AccountsRow row)
    {
        Assert.Equal("Example", row.Name);
        Assert.Equal(20m, row.Revenue);
        Assert.Equal(AccountState.Aktiv, row.StateCode);
        Assert.Equal("Alex", row.account_primary_contact.FirstName);
        Assert.Equal(2, row.contact_customer_accounts.Count);
        Assert.Equal("Lee", row.contact_customer_accounts[0].LastName);
        Assert.Equal("Example", row.contact_customer_accounts[0].contact_customer_accounts.Name);
        Assert.Null(typeof(AccountsRow).GetProperty("Id"));
    }

    [Microsoft.Xrm.Sdk.Client.EntityLogicalName("account")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812", Justification = "Used only as expression tree metadata.")]
    private sealed class Member : Account
    {
        [RelationshipSchemaName("custom_membership")]
        [RelationshipMetadata("ManyToMany", "member_fk", "custom_table", "source_fk", "Entity1", "bridge")]
        public IEnumerable<CustomTable> Tables { get; set; }
    }

    [Microsoft.Xrm.Sdk.Client.EntityLogicalName("custom_table")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812", Justification = "Used only as expression tree metadata.")]
    private sealed class CustomTable : Entity
    {
        public CustomTable()
            : base("custom_table")
        {
        }

        [AttributeLogicalName("custom_key")]
        public override Guid Id
        {
            get => base.Id;
            set => base.Id = value;
        }

        [RelationshipSchemaName("custom_membership")]
        [RelationshipMetadata("ManyToMany", "source_fk", "account", "member_fk", "Entity2", "bridge")]
        public IEnumerable<Account> Members { get; set; }

        [RelationshipSchemaName("missing_intersect")]
        [RelationshipMetadata("ManyToMany", "source_fk", "account", "member_fk", "Entity2")]
        public IEnumerable<Account> MissingMetadata { get; set; }

        [RelationshipSchemaName("custom_children")]
        [RelationshipMetadata("OneToMany", "custom_key", "account", "custom_parent", "Referenced")]
        public IEnumerable<Account> Children { get; set; }

        [RelationshipSchemaName("custom_owner_account")]
        [RelationshipMetadata("ManyToOne", "custom_owner", "account", "accountid", "Referencing")]
        public Account Owner { get; set; }
    }

    // Matches the attribute emitted into the proxy namespace by XrmContext.
    [AttributeUsage(AttributeTargets.Property)]
    private sealed class RelationshipMetadataAttribute(string relationshipType, string from, string target, string to, string role, string? intersectEntityName = null) : Attribute
    {
        public string RelationshipType { get; } = relationshipType;

        public string ThisEntityAttribute { get; } = from;

        public string RelatedEntity { get; } = target;

        public string RelatedEntityAttribute { get; } = to;

        public string ThisEntityRole { get; } = role;

        public string? IntersectEntityName { get; } = intersectEntityName;
    }
}