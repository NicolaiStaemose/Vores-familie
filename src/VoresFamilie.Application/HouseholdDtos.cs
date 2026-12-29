using VoresFamilie.Domain;

namespace VoresFamilie.Application;

public sealed record IngredientDto(string Name, string? Quantity);

public sealed record MealDto(DateOnly Date, string Title, string? Notes, Guid? DishId, IReadOnlyList<IngredientDto> Ingredients);

public sealed record SaveMealRequest(string Title, string? Notes, Guid? DishId, IReadOnlyList<IngredientDto>? Ingredients);

public sealed record DishDto(Guid Id, string Name, IReadOnlyList<IngredientDto> Ingredients);

public sealed record SaveDishRequest(string Name, IReadOnlyList<IngredientDto>? Ingredients);

/// <summary>Both dates are included.</summary>
public sealed record AddMealsToShoppingListRequest(DateOnly From, DateOnly To);

public sealed record AddToListResultDto(int Added, int AlreadyOnList);

public sealed record ShoppingItemDto(Guid Id, string Name, string? Quantity, ShoppingCategory Category, bool IsBought,
    DateTimeOffset? BoughtAt, string? BoughtByName, string? AddedByName, string? Store = null, decimal? Price = null);

/// <summary>AutoCategory = true means "work the department out from the name" (the Category value is then ignored).</summary>
public sealed record SaveShoppingItemRequest(string Name, string? Quantity, ShoppingCategory Category, bool AutoCategory,
    string? Store = null, decimal? Price = null);

public sealed record CategorySuggestionDto(ShoppingCategory Category);

/// <summary>Something the family buys about every week that is not on the list now.</summary>
public sealed record HabitDto(string Name, string? Quantity, ShoppingCategory Category, int TimesBought, int AverageDays, int DaysSinceLast,
    string? Store = null);

public sealed record FavoriteDto(Guid Id, string Name, string? Quantity, ShoppingCategory Category, string? Store = null);

public sealed record CleaningDto(Guid Id, string Name, string Room, int IntervalDays, Guid? AssigneeMemberId, string? AssigneeName,
    DateOnly? LastDoneOn, string? LastDoneByName, DateOnly NextDue, int DaysOverdue, CleaningStatus Status, bool CanMarkDone,
    int? Points = null, bool CanUndo = false);

public sealed record SaveCleaningRequest(string Name, string? Room, int IntervalDays, Guid? AssigneeMemberId, int? Points = null);

/// <summary>Date: when it was done (default today, at most 14 days back).</summary>
public sealed record MarkCleaningDoneRequest(DateOnly? Date);
