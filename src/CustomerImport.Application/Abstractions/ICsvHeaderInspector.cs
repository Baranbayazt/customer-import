namespace CustomerImport.Application.Abstractions;

public sealed record HeaderInspection(char Delimiter, IReadOnlyList<string> MissingColumns);

public interface ICsvHeaderInspector
{
    Task<HeaderInspection> InspectAsync(Stream content, CancellationToken cancellationToken);
}
