using CustomerImport.Domain.Validation;

namespace CustomerImport.Application.Imports;

public sealed record ValidCustomerRow(int RowNumber, string RawLine, ValidCustomer Customer);

public sealed record InvalidCustomerRow(int RowNumber, string RawLine, IReadOnlyList<string> ErrorCodes, string ErrorMessage);

/// <param name="LastRowNumber">Checkpoint: after commit, rows up to this line never need to be read again.</param>
public sealed record ImportBatch(Guid JobId, IReadOnlyList<ValidCustomerRow> ValidRows, IReadOnlyList<InvalidCustomerRow> InvalidRows, int LastRowNumber);

public sealed record BatchResult(int Inserted, int Invalid, int Duplicate)
{
    public int Processed => Inserted + Invalid + Duplicate;
}

public static class ImportFailureReasons
{
    public const string NoRowsImported = "Dosyadaki satırların hiçbiri aktarılamadı.";
    public const string FileUnreadable = "Yüklenen dosya okunamadı.";
    public const string Unexpected = "İşlem beklenmeyen bir hata nedeniyle yarıda kaldı.";
    public const string DatabaseUnavailable = "Veritabanına art arda ulaşılamadı; işlem son kaydedilen satırda durduruldu.";
    public const string FileChanged = "Saklanan dosya yüklendiği hâlinden farklı; işlenmedi.";
    public const string OutcomeNotRecorded = "İşlem sonucu ilk denemede kaydedilemedi; sayaçlar son kaydedilen hâlidir.";

    public static string MalformedFrom(int rowNumber) =>
        $"{rowNumber}. satırda tırnak işareti satır sonunu aşıyor (kapanmayan ya da başka satırda kapanan bir tırnak); dosyanın bu satırdan sonrası okunmadı.";
}
