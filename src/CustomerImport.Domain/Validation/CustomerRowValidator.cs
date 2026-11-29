using System.Globalization;
using CustomerImport.Domain.Common;

namespace CustomerImport.Domain.Validation;

/// <summary>
/// Validates one row and collects every violation, so the operator can fix a row in one go.
/// Pure and allocation-light: it runs once per row, up to a million times per file.
/// </summary>
public sealed class CustomerRowValidator(TimeProvider clock)
{
    public const int MaxCustomerIdLength = 50;
    public const int MaxNameLength = 100;
    private static readonly DateOnly MinBirthDate = new(1900, 1, 1);

    public CustomerValidationResult Validate(CustomerFields fields)
    {
        var errors = new List<string>(2);
        var now = clock.GetUtcNow();

        var customerId = Text(fields.CustomerId, MaxCustomerIdLength, ImportErrorCodes.RequiredCustomerId, ImportErrorCodes.CustomerIdTooLong, errors);
        var firstName = Text(fields.FirstName, MaxNameLength, ImportErrorCodes.RequiredFirstName, ImportErrorCodes.FirstNameTooLong, errors);
        var lastName = Text(fields.LastName, MaxNameLength, ImportErrorCodes.RequiredLastName, ImportErrorCodes.LastNameTooLong, errors);
        var nationalId = NationalIdValue(fields.NationalId.Trim(), errors);
        var email = EmailValue(fields.Email.Trim(), errors);
        var phone = PhoneValue(fields.Phone.Trim(), errors);
        var birthDate = BirthDateValue(fields.BirthDate.Trim(), TurkeyTime.DateOf(now), errors);
        var createdDate = CreatedDateValue(fields.CreatedDate.Trim(), now, errors);

        if (birthDate is { } birth && createdDate is { } created && TurkeyTime.DateOf(created) < birth)
        {
            errors.Add(ImportErrorCodes.CreatedDateBeforeBirthDate);
        }

        return errors.Count > 0
            ? new CustomerValidationResult(null, errors)
            : new CustomerValidationResult(
                new ValidCustomer(customerId, firstName, lastName, nationalId, email, phone, birthDate!.Value, createdDate!.Value),
                []);
    }

    private static string Text(string raw, int maxLength, string requiredCode, string tooLongCode, List<string> errors)
    {
        var value = raw.Trim();
        // Zero-width characters (format category) are not removed by Trim but show nothing on screen.
        if (value.All(c => char.IsWhiteSpace(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format))
        {
            errors.Add(requiredCode);
        }
        // Runes, not UTF-16 units: the documented limit is in characters, and an emoji is two units.
        else if (value.EnumerateRunes().Count() > maxLength)
        {
            errors.Add(tooLongCode);
        }

        return value;
    }

    private static string NationalIdValue(string value, List<string> errors)
    {
        var error = value.Length == 0 ? ImportErrorCodes.RequiredNationalId : NationalId.Validate(value);
        if (error is not null)
        {
            errors.Add(error);
        }

        return value;
    }

    private static string EmailValue(string value, List<string> errors)
    {
        if (value.Length == 0)
        {
            errors.Add(ImportErrorCodes.RequiredEmail);
        }
        else if (!EmailRule.TryNormalize(value, out var normalized))
        {
            errors.Add(ImportErrorCodes.InvalidEmail);
        }
        else
        {
            return normalized;
        }

        return value;
    }

    private static string PhoneValue(string value, List<string> errors)
    {
        if (value.Length == 0)
        {
            errors.Add(ImportErrorCodes.RequiredPhone);
        }
        else if (PhoneNormalizer.TryNormalize(value, out var normalized))
        {
            return normalized;
        }
        else
        {
            errors.Add(ImportErrorCodes.InvalidPhone);
        }

        return value;
    }

    private static DateOnly? BirthDateValue(string value, DateOnly today, List<string> errors)
    {
        if (value.Length == 0)
        {
            errors.Add(ImportErrorCodes.RequiredBirthDate);
            return null;
        }

        if (!DateFieldParser.TryParseBirthDate(value, out var date))
        {
            errors.Add(ImportErrorCodes.InvalidBirthDate);
            return null;
        }

        if (date < MinBirthDate || date > today)
        {
            errors.Add(ImportErrorCodes.BirthDateOutOfRange);
        }

        return date;
    }

    private static DateTimeOffset? CreatedDateValue(string value, DateTimeOffset now, List<string> errors)
    {
        if (value.Length == 0)
        {
            errors.Add(ImportErrorCodes.RequiredCreatedDate);
            return null;
        }

        if (!DateFieldParser.TryParseCreatedDate(value, out var created))
        {
            errors.Add(ImportErrorCodes.InvalidCreatedDate);
            return null;
        }

        if (created > now)
        {
            errors.Add(ImportErrorCodes.CreatedDateInFuture);
        }

        return created;
    }
}
