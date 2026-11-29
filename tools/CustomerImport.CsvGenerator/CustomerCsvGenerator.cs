using System.Globalization;
using CustomerImport.Domain.Validation;

namespace CustomerImport.CsvGenerator;

/// <summary>
/// Deterministic sample/benchmark data: valid customers with real check digits, plus a chosen share
/// of broken rows (one defect each) and in-file duplicates of earlier valid national IDs.
/// </summary>
public static class CustomerCsvGenerator
{
    private static readonly string[] FirstNames = ["Ayşe", "Mehmet", "Zeynep", "Mustafa", "Elif", "Ahmet", "Şule", "Çağrı", "Gülşen", "İsmail", "Öykü", "Ümit"];
    private static readonly string[] LastNames = ["Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Öztürk", "Aydın", "Arslan", "Doğan", "Kılıç", "Güneş", "Erdoğan"];
    private static readonly string[] EmailDomains = ["ornek.com", "posta.com.tr", "firma.io"];

    public static GenerationSummary Write(TextWriter writer, GeneratorOptions options)
    {
        var random = new Random(options.Seed);
        var validIds = new List<string>();
        var nextIdSeed = 100_000_000 + random.Next(0, 400_000_000);
        int valid = 0, invalid = 0, duplicate = 0;

        writer.Write(string.Join(',', CustomerCsvColumns.All));
        writer.Write('\n');

        for (var row = 1; row <= options.Rows; row++)
        {
            var roll = random.NextDouble();
            string line;
            if (roll < options.InvalidRate)
            {
                line = InvalidRow(random, row, NextNationalId(ref nextIdSeed));
                invalid++;
            }
            else if (roll < options.InvalidRate + options.DuplicateRate && validIds.Count > 0)
            {
                line = ValidRow(random, row, validIds[random.Next(validIds.Count)]);
                duplicate++;
            }
            else
            {
                var id = NextNationalId(ref nextIdSeed);
                validIds.Add(id);
                line = ValidRow(random, row, id);
                valid++;
            }

            writer.Write(line);
            writer.Write('\n');
        }

        return new GenerationSummary(options.Rows, valid, invalid, duplicate);
    }

    private static string NextNationalId(ref int seed)
    {
        var digits = (seed++).ToString(CultureInfo.InvariantCulture).Select(c => c - '0').ToArray();
        var (tenth, eleventh) = NationalId.ComputeCheckDigits(digits);
        return string.Concat(digits) + tenth + eleventh;
    }

    private static string ValidRow(Random random, int row, string nationalId) => Csv(ValidFields(random, row, nationalId));

    private static string[] ValidFields(Random random, int row, string nationalId)
    {
        var first = FirstNames[random.Next(FirstNames.Length)];
        var last = LastNames[random.Next(LastNames.Length)];
        var birth = new DateOnly(1950, 1, 1).AddDays(random.Next(0, 20_000));
        var created = new DateTime(2015, 1, 1, 0, 0, 0, DateTimeKind.Unspecified).AddMinutes(random.Next(0, 5_000_000));
        // Every tenth row uses the Turkish spellings and a quoted field, so the sample exercises them too.
        var turkishStyle = row % 10 == 0;

        return
        [
            $"C-{row:D7}",
            first,
            turkishStyle ? last + ", Jr." : last,
            nationalId,
            $"{Ascii(first)}.{Ascii(last)}{row}@{EmailDomains[row % EmailDomains.Length]}",
            turkishStyle ? $"+90 5{random.Next(30, 60)} {random.Next(100, 1000)} {random.Next(10, 100)} {random.Next(10, 100)}" : $"05{random.Next(30, 60)}{random.Next(1_000_000, 10_000_000)}",
            turkishStyle ? birth.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) : birth.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            created.ToString(turkishStyle ? "dd.MM.yyyy HH:mm:ss" : "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        ];
    }

    private static string InvalidRow(Random random, int row, string nationalId)
    {
        var fields = ValidFields(random, row, nationalId);
        switch (row % 9)
        {
            case 0: fields[3] = nationalId[..10] + (char)('0' + ((nationalId[10] - '0' + 1) % 10)); break; // wrong check digit
            case 1: fields[3] = "0" + nationalId[1..]; break;
            case 2: fields[4] = fields[4].Replace("@", "@@", StringComparison.Ordinal); break;
            case 3: fields[5] = "12345"; break;
            case 4: fields[1] = string.Empty; break;
            case 5: fields[6] = "2099-01-01"; break;
            case 6: return Csv(fields[..4]); // too few columns
            case 7: fields[^1] = "31/31/2024"; break;
            default: fields[^1] = "1940-01-01"; fields[^2] = "1960-01-01"; break; // created before birth
        }

        return Csv(fields);
    }

    private static string Csv(params string[] fields) =>
        string.Join(',', fields.Select(f => f.Contains(',') || f.Contains('"') ? $"\"{f.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : f));

    private static string Ascii(string value) => string.Concat(value.Select(c => c switch
    {
        'ç' or 'Ç' => 'c',
        'ğ' or 'Ğ' => 'g',
        'ı' or 'İ' or 'I' => 'i',
        'ö' or 'Ö' => 'o',
        'ş' or 'Ş' => 's',
        'ü' or 'Ü' => 'u',
        _ => char.ToLowerInvariant(c),
    }));
}
