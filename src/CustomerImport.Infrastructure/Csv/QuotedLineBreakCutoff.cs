namespace CustomerImport.Infrastructure.Csv;

/// <summary>
/// Ends the text at the first line break inside a quoted field. A quoted line break always stops
/// the import (csv-format.md), so nothing after it is needed; without the cut, the parser would
/// keep building one record across the rest of the file, which can be hundreds of megabytes.
/// The parser then sees a record that ends inside quotes, which the row reader reports as the
/// line where the quote was opened.
/// </summary>
internal sealed class QuotedLineBreakCutoff(TextReader inner, char delimiter) : TextReader
{
    private bool _inQuotes;
    private bool _quoteInQuotes; // a '"' inside quotes: either the start of "" or the closing quote
    private bool _atFieldStart = true;
    private bool _cut;

    public override int Read(char[] buffer, int index, int count) => Read(buffer.AsSpan(index, count));

    public override int Read(Span<char> buffer) => _cut ? 0 : Scan(buffer[..inner.Read(buffer)]);

    public override async ValueTask<int> ReadAsync(Memory<char> buffer, CancellationToken cancellationToken = default)
    {
        if (_cut)
        {
            return 0;
        }

        var read = await inner.ReadAsync(buffer, cancellationToken);
        return Scan(buffer.Span[..read]);
    }

    public override Task<int> ReadAsync(char[] buffer, int index, int count) => ReadAsync(buffer.AsMemory(index, count)).AsTask();

    public override int Read()
    {
        Span<char> one = stackalloc char[1];
        return Read(one) == 0 ? -1 : one[0];
    }

    public override int Peek() => _cut ? -1 : inner.Peek();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            inner.Dispose();
        }

        base.Dispose(disposing);
    }

    // Same rules as CsvQuoting, kept as state so a field can span several reads.
    private int Scan(ReadOnlySpan<char> chars)
    {
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            if (_quoteInQuotes)
            {
                _quoteInQuotes = false;
                if (c == '"')
                {
                    continue; // "" is an escaped quote
                }

                _inQuotes = false;
            }

            if (_inQuotes)
            {
                if (c == '"')
                {
                    _quoteInQuotes = true;
                }
                else if (c == '\n')
                {
                    _cut = true;
                    return i;
                }
            }
            else if (c == '"' && _atFieldStart)
            {
                _inQuotes = true;
                _atFieldStart = false;
            }
            else
            {
                _atFieldStart = c == delimiter || c == '\n';
            }
        }

        return chars.Length;
    }
}
