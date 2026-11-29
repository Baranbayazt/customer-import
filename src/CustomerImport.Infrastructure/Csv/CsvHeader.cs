using CustomerImport.Domain.Validation;

namespace CustomerImport.Infrastructure.Csv;

/// <summary>Lenient header matching: "Customer ID" = "CustomerId" = "customer_id" (Q-05).</summary>
internal static class CsvHeader
{
    public static string Normalize(string name) =>
        string.Concat(name.Where(c => !char.IsWhiteSpace(c) && c is not '_' and not '-')).ToUpperInvariant();

    public static IReadOnlyList<string> MissingColumns(IEnumerable<string> header)
    {
        var present = header.Select(Normalize).ToHashSet(StringComparer.Ordinal);
        return CustomerCsvColumns.All.Where(column => !present.Contains(Normalize(column))).ToList();
    }
}
