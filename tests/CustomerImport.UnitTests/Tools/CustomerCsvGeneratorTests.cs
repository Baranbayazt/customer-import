using System.Text;
using CustomerImport.CsvGenerator;
using CustomerImport.Domain.Validation;
using CustomerImport.Infrastructure.Csv;
using Microsoft.Extensions.Time.Testing;

namespace CustomerImport.UnitTests.Tools;

public class CustomerCsvGeneratorTests
{
    private static (string Csv, GenerationSummary Summary) Generate(GeneratorOptions options)
    {
        var writer = new StringWriter();
        var summary = CustomerCsvGenerator.Write(writer, options);
        return (writer.ToString(), summary);
    }

    [Fact]
    public void Same_seed_produces_identical_files_and_another_seed_does_not()
    {
        var options = new GeneratorOptions(Rows: 500, InvalidRate: 0.1, DuplicateRate: 0.05, Seed: 7);

        Generate(options).Csv.ShouldBe(Generate(options).Csv);
        Generate(options with { Seed = 8 }).Csv.ShouldNotBe(Generate(options).Csv);
    }

    [Fact]
    public async Task Summary_matches_what_the_importer_will_find()
    {
        var (csv, summary) = Generate(new GeneratorOptions(Rows: 2_000, InvalidRate: 0.08, DuplicateRate: 0.04, Seed: 2026));
        var validator = new CustomerRowValidator(new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 0, 0, 0, TimeSpan.Zero)));
        var seen = new HashSet<string>();
        int valid = 0, invalid = 0, duplicate = 0, rows = 0;

        await foreach (var row in new CsvRowReader().ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes(csv)), ',', CancellationToken.None))
        {
            rows++;
            var result = row.Fields is null ? null : validator.Validate(row.Fields);
            if (result?.Customer is not { } customer)
            {
                invalid++;
            }
            else if (seen.Add(customer.NationalId))
            {
                valid++;
            }
            else
            {
                duplicate++;
            }
        }

        rows.ShouldBe(2_000);
        summary.ShouldBe(new GenerationSummary(2_000, valid, invalid, duplicate));
        invalid.ShouldBeGreaterThan(100);
        duplicate.ShouldBeGreaterThan(40);
    }

    [Fact]
    public void Header_has_the_eight_assignment_columns()
    {
        var (csv, _) = Generate(new GeneratorOptions(Rows: 1, InvalidRate: 0, DuplicateRate: 0, Seed: 1));

        csv.Split('\n')[0].ShouldBe(string.Join(',', CustomerCsvColumns.All));
    }

    [Fact]
    public void Clean_file_has_no_errors_or_duplicates()
    {
        var (_, summary) = Generate(new GeneratorOptions(Rows: 300, InvalidRate: 0, DuplicateRate: 0, Seed: 3));

        summary.ShouldBe(new GenerationSummary(300, 300, 0, 0));
    }

    [Theory]
    [InlineData(new[] { "--rows", "10", "--invalid-rate", "0.5", "--duplicate-rate", "0.1", "--seed", "4", "-o", "x.csv" }, 10, 0.5, 0.1, 4, "x.csv")]
    [InlineData(new[] { "--rows", "3" }, 3, 0.05, 0.03, 2026, null)]
    public void Arguments_are_parsed_with_defaults(string[] args, int rows, double invalid, double duplicate, int seed, string? output)
    {
        var (options, path) = GeneratorOptions.Parse(args);

        options.ShouldBe(new GeneratorOptions(rows, invalid, duplicate, seed));
        path.ShouldBe(output);
    }

    [Theory]
    [InlineData(new[] { "--rows", "0" })]
    [InlineData(new[] { "--invalid-rate", "1.5" })]
    [InlineData(new[] { "--unknown" })]
    public void Invalid_arguments_are_rejected(string[] args)
    {
        Should.Throw<ArgumentException>(() => GeneratorOptions.Parse(args));
    }
}
