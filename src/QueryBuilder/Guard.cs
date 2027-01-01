namespace DataverseQuery.QueryBuilder;

internal static class Guard
{
    internal static void ThrowIfNull(object? value, string paramName)
    {
        if (value is null)
        {
            throw new ArgumentNullException(paramName);
        }
    }
}