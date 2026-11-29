using System.Text;
using CustomerImport.Domain.Validation;

namespace CustomerImport.IntegrationTests.Fixtures;

/// <summary>Builds customer CSV files with valid, unique national IDs.</summary>
public sealed class CsvBuilder
{
    private static long _sequence = Random.Shared.Next(100_000, 900_000) * 1000L;
    private readonly StringBuilder _content = new();
    private readonly char _delimiter;

    public CsvBuilder(char delimiter = ',')
    {
        _delimiter = delimiter;
        _content.Append(string.Join(delimiter, CustomerCsvColumns.All)).Append('\n');
    }

    public static string NextNationalId()
    {
        var seed = Interlocked.Increment(ref _sequence);
        var digits = $"{(seed % 900_000_000) + 100_000_000}".Select(c => c - '0').ToArray();
        var (tenth, eleventh) = NationalId.ComputeCheckDigits(digits);
        return string.Concat(digits) + tenth + eleventh;
    }

    public CsvBuilder Valid(string? nationalId = null, string? customerId = null)
    {
        var id = nationalId ?? NextNationalId();
        return Raw(string.Join(_delimiter, customerId ?? "C-" + id, "Ayşe", "Yılmaz", id, $"u{id}@ornek.com", "05321234567", "1990-04-12", "2024-01-15"));
    }

    public CsvBuilder ValidRows(int count)
    {
        for (var i = 0; i < count; i++)
        {
            Valid();
        }

        return this;
    }

    public CsvBuilder Raw(string line)
    {
        _content.Append(line).Append('\n');
        return this;
    }

    public string Build() => _content.ToString();
}
