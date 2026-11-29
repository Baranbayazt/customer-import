namespace CustomerImport.Domain.Validation;

/// <summary>Header names required by the assignment, in their documented order.</summary>
public static class CustomerCsvColumns
{
    public const string CustomerId = "Customer ID";
    public const string FirstName = "First Name";
    public const string LastName = "Last Name";
    public const string NationalId = "National ID";
    public const string Email = "Email";
    public const string Phone = "Phone";
    public const string BirthDate = "Birth Date";
    public const string CreatedDate = "Created Date";

    public static IReadOnlyList<string> All { get; } =
        [CustomerId, FirstName, LastName, NationalId, Email, Phone, BirthDate, CreatedDate];
}
