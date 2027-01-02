namespace DataverseQuery.Tests;

public sealed class DataverseFactAttribute : FactAttribute
{
    public DataverseFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DATAVERSEQUERY_TEST_CONNECTION")))
        {
            Skip = "Set DATAVERSEQUERY_TEST_CONNECTION to run the read-only Dataverse test.";
        }
    }
}