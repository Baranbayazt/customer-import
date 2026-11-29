namespace CustomerImport.Domain.Common;

/// <summary>Audit columns shared by every table (created_date, modified_date, is_active).</summary>
public abstract class BaseEntity
{
    protected BaseEntity()
    {
    }

    protected BaseEntity(DateTimeOffset createdDate)
    {
        CreatedDate = createdDate;
        ModifiedDate = createdDate;
        IsActive = true;
    }

    public DateTimeOffset CreatedDate { get; protected set; }

    public DateTimeOffset ModifiedDate { get; protected set; }

    public bool IsActive { get; protected set; }

    public void Deactivate(DateTimeOffset now)
    {
        IsActive = false;
        ModifiedDate = now;
    }
}
