namespace CustomerImport.Domain.Validation;

/// <summary>Row-level error codes and their Turkish messages — the single catalogue (contracts/csv-format.md).</summary>
public static class ImportErrorCodes
{
    public const string RequiredCustomerId = "REQUIRED_CUSTOMER_ID";
    public const string CustomerIdTooLong = "CUSTOMER_ID_TOO_LONG";
    public const string RequiredFirstName = "REQUIRED_FIRST_NAME";
    public const string FirstNameTooLong = "FIRST_NAME_TOO_LONG";
    public const string RequiredLastName = "REQUIRED_LAST_NAME";
    public const string LastNameTooLong = "LAST_NAME_TOO_LONG";
    public const string RequiredNationalId = "REQUIRED_NATIONAL_ID";
    public const string InvalidNationalIdFormat = "INVALID_NATIONAL_ID_FORMAT";
    public const string InvalidNationalIdChecksum = "INVALID_NATIONAL_ID_CHECKSUM";
    public const string RequiredEmail = "REQUIRED_EMAIL";
    public const string InvalidEmail = "INVALID_EMAIL";
    public const string RequiredPhone = "REQUIRED_PHONE";
    public const string InvalidPhone = "INVALID_PHONE";
    public const string RequiredBirthDate = "REQUIRED_BIRTH_DATE";
    public const string InvalidBirthDate = "INVALID_BIRTH_DATE";
    public const string BirthDateOutOfRange = "BIRTH_DATE_OUT_OF_RANGE";
    public const string RequiredCreatedDate = "REQUIRED_CREATED_DATE";
    public const string InvalidCreatedDate = "INVALID_CREATED_DATE";
    public const string CreatedDateInFuture = "CREATED_DATE_IN_FUTURE";
    public const string CreatedDateBeforeBirthDate = "CREATED_DATE_BEFORE_BIRTH_DATE";
    public const string MalformedRow = "MALFORMED_ROW";
    public const string DuplicateNationalIdInFile = "DUPLICATE_NATIONAL_ID_IN_FILE";
    public const string DuplicateNationalIdExisting = "DUPLICATE_NATIONAL_ID_EXISTING";

    private static readonly Dictionary<string, string> Messages = new()
    {
        [RequiredCustomerId] = "Müşteri numarası zorunlu.",
        [CustomerIdTooLong] = "Müşteri numarası en fazla 50 karakter olabilir.",
        [RequiredFirstName] = "Ad zorunlu.",
        [FirstNameTooLong] = "Ad en fazla 100 karakter olabilir.",
        [RequiredLastName] = "Soyad zorunlu.",
        [LastNameTooLong] = "Soyad en fazla 100 karakter olabilir.",
        [RequiredNationalId] = "T.C. kimlik numarası zorunlu.",
        [InvalidNationalIdFormat] = "T.C. kimlik numarası 0 ile başlamayan 11 haneli bir sayı olmalı.",
        [InvalidNationalIdChecksum] = "T.C. kimlik numarasının kontrol haneleri hatalı.",
        [RequiredEmail] = "E-posta zorunlu.",
        [InvalidEmail] = "E-posta adresi geçersiz.",
        [RequiredPhone] = "Telefon zorunlu.",
        [InvalidPhone] = "Telefon numarası geçersiz.",
        [RequiredBirthDate] = "Doğum tarihi zorunlu.",
        [InvalidBirthDate] = "Doğum tarihi okunamadı.",
        [BirthDateOutOfRange] = "Doğum tarihi geçerli aralıkta değil.",
        [RequiredCreatedDate] = "Kayıt tarihi zorunlu.",
        [InvalidCreatedDate] = "Kayıt tarihi okunamadı.",
        [CreatedDateInFuture] = "Kayıt tarihi gelecekte olamaz.",
        [CreatedDateBeforeBirthDate] = "Kayıt tarihi doğum tarihinden önce olamaz.",
        [MalformedRow] = "Satır yapısı bozuk (sütun sayısı ya da tırnaklar hatalı).",
        [DuplicateNationalIdInFile] = "T.C. kimlik numarası bu dosyada daha önce geçti.",
        [DuplicateNationalIdExisting] = "T.C. kimlik numarası sistemde zaten kayıtlı.",
    };

    public static string Message(string code) => Messages[code];

    public static string ComposeMessage(IEnumerable<string> codes) => string.Join(' ', codes.Select(Message));
}
