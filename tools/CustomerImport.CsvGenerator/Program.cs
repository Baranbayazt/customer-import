using CustomerImport.CsvGenerator;

try
{
    var (options, output) = GeneratorOptions.Parse(args);
    using var writer = output is null ? Console.Out : new StreamWriter(output, append: false, new System.Text.UTF8Encoding(false));
    var summary = CustomerCsvGenerator.Write(writer, options);
    await Console.Error.WriteLineAsync($"rows={summary.Rows} valid={summary.Valid} invalid={summary.Invalid} duplicate={summary.Duplicate}");
    return 0;
}
catch (ArgumentException exception)
{
    await Console.Error.WriteLineAsync(exception.Message);
    await Console.Error.WriteLineAsync("usage: --rows N [--invalid-rate 0.05] [--duplicate-rate 0.03] [--seed 2026] [-o file.csv]");
    return 1;
}
