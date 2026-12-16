namespace CollateralValuation.Domain.Common;

public abstract class Entity
{
    public Guid Id { get; protected set; } = Guid.NewGuid();
}

public abstract class AuditableEntity : Entity
{
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
}

/// <summary>Нарушение бизнес-правила. В Web превращается в 422 / 400.</summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}
