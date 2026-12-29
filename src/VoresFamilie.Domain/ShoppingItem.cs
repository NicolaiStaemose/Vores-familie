namespace VoresFamilie.Domain;

public sealed class ShoppingItem
{
    private ShoppingItem() { }

    public Guid Id { get; private set; }
    public Guid FamilyId { get; private set; }
    public string Name { get; private set; } = "";
    /// <summary>Free text such as "2 stk." or "500 g".</summary>
    public string? Quantity { get; private set; }
    public ShoppingCategory Category { get; private set; }
    /// <summary>The shop the item should be bought in; null means anywhere.</summary>
    public string? Store { get; private set; }
    /// <summary>Offer price in kroner, when the family has written one down.</summary>
    public decimal? Price { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Guid CreatedByMemberId { get; private set; }
    public DateTimeOffset? BoughtAt { get; private set; }
    public Guid? BoughtByMemberId { get; private set; }

    public bool IsBought => BoughtAt is not null;

    public static ShoppingItem Create(Guid familyId, string name, string? quantity, ShoppingCategory? category,
        Guid createdBy, DateTimeOffset now, string? store = null, decimal? price = null)
    {
        var item = new ShoppingItem { Id = Guid.NewGuid(), FamilyId = familyId, CreatedByMemberId = createdBy, CreatedAt = now };
        item.Apply(name, quantity, category, store, price);
        return item;
    }

    /// <summary>A null category means "work it out from the name".</summary>
    public void Apply(string name, string? quantity, ShoppingCategory? category, string? store = null, decimal? price = null)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Skriv, hvad der skal købes.");
        Name = name.Trim();
        Quantity = string.IsNullOrWhiteSpace(quantity) ? null : quantity.Trim();
        Category = category ?? ShoppingCategories.Suggest(Name);
        Store = ShopStore.Clean(store);
        if (price is <= 0 or > 100_000) throw new DomainException("Skriv prisen i kroner, fx 12,95.");
        Price = price is { } p ? Math.Round(p, 2) : null;
    }

    public void Buy(Guid memberId, DateTimeOffset now)
    {
        if (IsBought) return;
        BoughtAt = now;
        BoughtByMemberId = memberId;
    }

    public void Unbuy()
    {
        BoughtAt = null;
        BoughtByMemberId = null;
    }

    public bool HasName(string name) => string.Equals(Name, name.Trim(), StringComparison.OrdinalIgnoreCase);
}

/// <summary>A regular item ("faste varer") that can be put on the list with one tap.</summary>
public sealed class FavoriteItem
{
    private FavoriteItem() { }

    public Guid Id { get; private set; }
    public Guid FamilyId { get; private set; }
    public string Name { get; private set; } = "";
    public string? Quantity { get; private set; }
    public ShoppingCategory Category { get; private set; }
    public string? Store { get; private set; }

    public static FavoriteItem Create(Guid familyId, string name, string? quantity, ShoppingCategory? category, string? store = null)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Skriv, hvad den faste vare hedder.");
        var trimmed = name.Trim();
        return new FavoriteItem
        {
            Id = Guid.NewGuid(),
            FamilyId = familyId,
            Name = trimmed,
            Quantity = string.IsNullOrWhiteSpace(quantity) ? null : quantity.Trim(),
            Category = category ?? ShoppingCategories.Suggest(trimmed),
            Store = ShopStore.Clean(store),
        };
    }
}

public static class ShopStore
{
    public const int MaxLength = 50;

    public static string? Clean(string? store)
    {
        if (string.IsNullOrWhiteSpace(store)) return null;
        var trimmed = store.Trim();
        return trimmed.Length <= MaxLength ? trimmed : throw new DomainException("Butiksnavnet er for langt.");
    }
}
