using CustomerImport.Domain.Validation;

namespace CustomerImport.Infrastructure.Csv;

/// <summary>Lenient header matching: "Customer ID" = "CustomerId" = "customer_id" (Q-05).</summary>
internal static class CsvHeader
{
    // Turkish Excel capitalises i as İ (and I lower-cases to ı); both are folded back to a plain I.
    public static string Normalize(string name) =>
        string.Concat(name.Where(c => !char.IsWhiteSpace(c) && c is not '_' and not '-')).ToUpperInvariant()
            .Replace('İ', 'I').Replace('ı', 'I');

    public static IReadOnlyList<string> MissingColumns(IEnumerable<string> header)
    {
        var present = header.Select(Normalize).ToHashSet(StringComparer.Ordinal);
        return CustomerCsvColumns.All.Where(column => !present.Contains(Normalize(column))).ToList();
    }
}
