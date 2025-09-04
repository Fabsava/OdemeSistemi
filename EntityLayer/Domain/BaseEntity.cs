using NUlid;

namespace EntityLayer.Domain;

public class BaseEntity
{
    public string Id { get; private set; } = default!;

    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    // RowVersion: eşzamanlılık (concurrency) için (EF Core ile)
    public byte[]? RowVersion { get; private set; }

    internal void TouchCreate(DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(Id))
            Id = Ulid.NewUlid(utcNow).ToString(); // ör: 01J7Z6G4E3Q5X1ZKQ9Z1W9S8YT

        CreatedAt = utcNow;
        UpdatedAt = utcNow;
    }

    internal void TouchUpdate(DateTime utcNow)
    {
        UpdatedAt = utcNow;
    }
}