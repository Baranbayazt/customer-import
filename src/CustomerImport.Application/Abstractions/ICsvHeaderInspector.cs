namespace CustomerImport.Application.Abstractions;

/// <param name="HasOpenQuote">The header line ends inside quotes, so its columns cannot be trusted.</param>
public sealed record HeaderInspection(char Delimiter, IReadOnlyList<string> MissingColumns, bool HasOpenQuote = false);

public interface ICsvHeaderInspector
{
    Task<HeaderInspection> InspectAsync(Stream content, CancellationToken cancellationToken);
}
