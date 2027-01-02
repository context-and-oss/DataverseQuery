# DataverseQuery

**Strongly-typed QueryExpression builder for Dataverse (.NET 10 and .NET Framework 4.8)**

## Overview

DataverseQuery provides a fluent, strongly-typed builder pattern for constructing `QueryExpression` objects for Microsoft Dataverse (Dynamics 365). It enables type-safe, readable, and maintainable query construction, including support for navigation property expansion and extension methods for easy retrieval.

- **Strongly-typed**: Use C# expressions for columns, filters, and relationships.
- **Fluent API**: Chainable methods for building complex queries.
- **Expandable**: Supports 1:N, N:1 and N:N relationships, including nested expansions.
- **Dual targeting**: Supports .NET 10 (`net10.0`) and .NET Framework 4.8 (`net48`).

## Installation

Install via NuGet:

```
dotnet add package DataverseQuery
```

Or via the NuGet Package Manager:

```
PM> Install-Package DataverseQuery
```

## Usage

### Generate a query and a typed mapper

The source generator requires a Roslyn 4.8 or newer compiler. For .NET Framework 4.8 projects, set `<LangVersion>12.0</LangVersion>` in your project file.

Write the query directly inside a method in a `partial` class. Choose a name for the result in `.Build<DirectoryRow>()`. **Do not declare `DirectoryRow` yourself**: the package's C# source generator creates it from the inline `Select` and `Expand` calls. This example uses the early-bound proxies from the test project:

```csharp
using DataverseQuery.QueryBuilder;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using SharedContext;

public partial class AccountQueries
{
    public void PrintPage(IOrganizationService service, string prefix)
    {
        var pattern = prefix + "%";
        var (query, map) = new QueryExpressionBuilder<Account>()
            .Where(a => a.Name, ConditionOperator.Like, pattern)
            .Select(a => a.Name, a => a.StateCode)
            .Expand(a => a.account_primary_contact, b => b.Select(c => c.FirstName))
            .Expand(a => a.contact_customer_accounts, b => b
                .Where(c => c.LastName, ConditionOperator.NotNull)
                .Select(c => c.LastName))
            .Build<DirectoryRow>();

        EntityCollection page = service.RetrieveMultiple(query);
        foreach (DirectoryRow row in map(page))
            Print(row);
    }

    private static void Print(DirectoryRow row)
    {
        Console.WriteLine($"{row.Name}: {row.account_primary_contact?.FirstName}");
        foreach (var contact in row.contact_customer_accounts)
            Console.WriteLine(contact.LastName);
        // row.Revenue would not compile: Revenue was not selected.
    }
}
```

`Build<DirectoryRow>()` returns a `ProjectedQuery<DirectoryRow>` with `Query` and `Mapper` properties. The generated records are private to the containing class. Record names stay the same when filters, locals or column order change. Nested types use the navigation path, e.g. `DirectoryRow_account_primary_contact`. Removing a column breaks helpers that still use it. The mapper uses the proxy getters, so money and choice values have the same types as on the proxy.

- Use a unique result name for each query in a top-level, non-generic partial class. Start with `new QueryExpressionBuilder<T>()` and chain calls directly. Use simple `x => x.Property` selectors and select at least one mapped column at each level. Dynamic builder composition is available with plain `Build()` below.
- Projected expansions are left outer joins. A missing reference maps to `null`, a missing collection to an empty `IReadOnlyList<T>`. Link filters restrict matches, not parents. Nested expansions are supported. XrmContext's `RelationshipMetadata` supplies join keys; older proxies need a lookup on the referencing navigation.
- Dataverse returns flat rows. The mapper groups by root ID and linked primary keys within each parent, preserving first-seen order. Link IDs needed for grouping are requested automatically but not exposed unless selected. `Top` and paging apply to **flat rows**, not whole parent collections. Combine pages before mapping if a parent can span pages.
- `Query` is a normal SDK `QueryExpression`. You can configure ordering, paging and other SDK options before execution. Keep the selected columns, aliases, links and IDs intact for the mapper.

### Many-to-many relationships

Use `Expand` on a collection just like a one-to-many relationship. For example, with XrmContext proxies for teams and users:

```csharp
var (query, map) = new QueryExpressionBuilder<Team>()
    .Select(t => t.Name)
    .Expand(t => t.teammembership_association, users => users.Select(u => u.FullName))
    .Build<TeamRow>();

var teams = map(service.RetrieveMultiple(query));
```

Query construction is offline. XrmContext's `RelationshipMetadata` supplies the intersect columns and `IntersectEntityName` for both directions. If your proxies predate this field, regenerate them before using N:N expansions. The collection contains only projected users, with no intermediate record. Each N:N expansion uses two SDK links. The schema name is not used as a guess for the table name.

### Filter parents by related records

Use a collection navigation to qualify parents without returning the related records. For example, select only the names of teams that have members and whose members are all enabled:

```csharp
var (query, map) = new QueryExpressionBuilder<Team>()
    .WhereAny(t => t.teammembership_association)
    .WhereAll(t => t.teammembership_association, users => users
        .Where(u => u.IsDisabled, ConditionOperator.Equal, false))
    .Select(t => t.Name)
    .Build<TeamLabel>();
```

| Method | Parent qualifies when | Empty collection |
| --- | --- | --- |
| `WhereAny(navigation, predicate)` | At least one matches | No |
| `WhereNotAny(navigation, predicate)` | None match | Yes |
| `WhereAll(navigation, predicate)` | Every record matches | Yes |
| `WhereNotAll(navigation, predicate)` | At least one fails | No |

Omit the predicate on `WhereAny` or `WhereNotAny` to test for presence or absence. `WhereAll` and `WhereNotAll` check for counterexamples: a null `IsDisabled` fails the equality test above. Operators that cannot be safely inverted throw `NotSupportedException` during configuration.

The predicate supports `Where`, condition groups, condition extensions and nested relationship filters. `WhereAny(group => ...)` and `WhereAll(group => ...)` still group conditions with OR and AND. Relationship filters work with `Build()` and `Build<TResult>()` and use the same 1:N and N:N metadata as `Expand`. To also return related records, add an independent `Expand` with its own selection and criteria.

### Build a plain QueryExpression

For dynamic composition without a generated mapper, use `Build()`. Plain `Build()` uses inner joins and returns the SDK query only:

```csharp
var query = new QueryExpressionBuilder<Account>()
    .Select(a => a.Name, a => a.AccountNumber)
    .WhereAny(group => group
        .Where(a => a.Name, ConditionOperator.Like, "A%")
        .Where(a => a.AccountNumber, ConditionOperator.Equal, "123"))
    .Top(10)
    .Build();
```

## Development

The optional read-only membership integration test runs when `DATAVERSEQUERY_TEST_CONNECTION` is set to a Dataverse `ServiceClient` connection string. It compares filters against an outer join for up to 50 teams. Use a test environment with visible team memberships and fewer than one page of joined results.

### CI/CD Pipelines

This repository includes automated CI/CD pipelines:

- **PR Pipeline**: Runs on pull requests to validate code formatting, build, and tests
- **Release Pipeline**: Automatically publishes NuGet packages when version tags are pushed

To create a release:
1. Tag your commit with a version (e.g., `git tag v1.0.0`)
2. Push the tag (`git push origin v1.0.0`)
3. The release pipeline will automatically build and publish the NuGet package

**One-time setup for NuGet Trusted Publishing (OIDC):**
1. On NuGet.org, create a Trusted Publishing policy for `delegateas/DataverseQuery` and workflow `release.yml`. Leave the environment blank.
2. Set the GitHub Actions repository variable `NUGET_USER` to the NuGet.org username of the account that created the policy. No stored API key is required.

### Contributing

Before submitting a pull request:
1. Run `dotnet format` to ensure code formatting compliance
2. Run `dotnet build --configuration Release` to verify the build passes with zero warnings
3. Run `dotnet test --configuration Release` to ensure all tests pass

The PR pipeline enforces these requirements and treats all warnings as errors.

## License

MIT License. See [LICENSE](LICENSE) for details.
