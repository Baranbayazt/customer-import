namespace CustomerImport.Domain.Validation;

/// <summary>The eight raw CSV values of one row, exactly as read.</summary>
public sealed record CustomerFields(
    string CustomerId,
    string FirstName,
    string LastName,
    string NationalId,
    string Email,
    string Phone,
    string BirthDate,
    string CreatedDate);

/// <summary>A row that passed validation, with normalised values ready to be stored.</summary>
public sealed record ValidCustomer(
    string CustomerId,
    string FirstName,
    string LastName,
    string NationalId,
    string Email,
    string Phone,
    DateOnly BirthDate,
    DateTimeOffset CreatedDate);

public sealed record CustomerValidationResult(ValidCustomer? Customer, IReadOnlyList<string> ErrorCodes)
{
    public bool IsValid => Customer is not null;
}
