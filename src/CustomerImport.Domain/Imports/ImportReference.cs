using System.Globalization;
using CustomerImport.Domain.Common;

namespace CustomerImport.Domain.Imports;

/// <summary>Human-readable job number, e.g. IMP-20261129-000042 (Istanbul date + database sequence).</summary>
public static class ImportReference
{
    public static string Create(DateTimeOffset utcNow, long sequence) =>
        string.Create(CultureInfo.InvariantCulture, $"IMP-{TurkeyTime.DateOf(utcNow):yyyyMMdd}-{sequence:D6}");
}
