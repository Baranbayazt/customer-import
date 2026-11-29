using System.Globalization;

namespace CustomerImport.CsvGenerator;

public sealed record GeneratorOptions(int Rows, double InvalidRate, double DuplicateRate, int Seed)
{
    public static (GeneratorOptions Options, string? OutputPath) Parse(string[] args)
    {
        var options = new GeneratorOptions(Rows: 10_000, InvalidRate: 0.05, DuplicateRate: 0.03, Seed: 2026);
        string? output = null;

        for (var i = 0; i < args.Length; i += 2)
        {
            var value = i + 1 < args.Length ? args[i + 1] : throw new ArgumentException($"Missing value for {args[i]}.");
            options = args[i] switch
            {
                "--rows" => options with { Rows = int.Parse(value, CultureInfo.InvariantCulture) },
                "--invalid-rate" => options with { InvalidRate = double.Parse(value, CultureInfo.InvariantCulture) },
                "--duplicate-rate" => options with { DuplicateRate = double.Parse(value, CultureInfo.InvariantCulture) },
                "--seed" => options with { Seed = int.Parse(value, CultureInfo.InvariantCulture) },
                "-o" or "--out" => options,
                _ => throw new ArgumentException($"Unknown option {args[i]}."),
            };
            output = args[i] is "-o" or "--out" ? value : output;
        }

        if (options.Rows <= 0 || options.InvalidRate is < 0 or > 1 || options.DuplicateRate is < 0 or > 1 || options.InvalidRate + options.DuplicateRate > 1)
        {
            throw new ArgumentException("Rows must be positive and rates must be between 0 and 1.");
        }

        return (options, output);
    }
}

/// <summary>What the importer is expected to report for the generated file.</summary>
public sealed record GenerationSummary(int Rows, int Valid, int Invalid, int Duplicate);
