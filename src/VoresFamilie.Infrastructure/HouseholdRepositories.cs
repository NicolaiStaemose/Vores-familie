using Microsoft.EntityFrameworkCore;
using VoresFamilie.Application;
using VoresFamilie.Domain;

namespace VoresFamilie.Infrastructure;

internal sealed class MealRepository(AppDbContext db) : IMealRepository
{
    public async Task<IReadOnlyList<MealPlanEntry>> GetEntriesAsync(Guid familyId, DateOnly from, DateOnly to, CancellationToken ct = default) =>
        await db.MealPlanEntries.Where(e => e.FamilyId == familyId && e.Date >= from && e.Date <= to).ToListAsync(ct);

    public Task<MealPlanEntry?> FindEntryAsync(Guid familyId, DateOnly date, CancellationToken ct = default) =>
        db.MealPlanEntries.FirstOrDefaultAsync(e => e.FamilyId == familyId && e.Date == date, ct);

    public async Task AddEntryAsync(MealPlanEntry entry, CancellationToken ct = default) => await db.MealPlanEntries.AddAsync(entry, ct);

    public Task RemoveEntryAsync(MealPlanEntry entry, CancellationToken ct = default)
    {
        db.MealPlanEntries.Remove(entry);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<Dish>> GetDishesAsync(Guid familyId, CancellationToken ct = default) =>
        await db.Dishes.Where(d => d.FamilyId == familyId).ToListAsync(ct);

    public Task<Dish?> GetDishAsync(Guid id, CancellationToken ct = default) => db.Dishes.FirstOrDefaultAsync(d => d.Id == id, ct);

    public async Task AddDishAsync(Dish dish, CancellationToken ct = default) => await db.Dishes.AddAsync(dish, ct);

    public Task RemoveDishAsync(Dish dish, CancellationToken ct = default)
    {
        db.Dishes.Remove(dish);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}

internal sealed class ShoppingRepository(AppDbContext db) : IShoppingRepository
{
    public async Task<IReadOnlyList<ShoppingItem>> GetItemsAsync(Guid familyId, CancellationToken ct = default) =>
        await db.ShoppingItems.Where(i => i.FamilyId == familyId).ToListAsync(ct);

    public Task<ShoppingItem?> GetItemAsync(Guid id, CancellationToken ct = default) => db.ShoppingItems.FirstOrDefaultAsync(i => i.Id == id, ct);

    public async Task AddItemAsync(ShoppingItem item, CancellationToken ct = default) => await db.ShoppingItems.AddAsync(item, ct);

    public Task RemoveItemsAsync(IEnumerable<ShoppingItem> items, CancellationToken ct = default)
    {
        db.ShoppingItems.RemoveRange(items);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<FavoriteItem>> GetFavoritesAsync(Guid familyId, CancellationToken ct = default) =>
        await db.FavoriteItems.Where(f => f.FamilyId == familyId).ToListAsync(ct);

    public Task<FavoriteItem?> GetFavoriteAsync(Guid id, CancellationToken ct = default) => db.FavoriteItems.FirstOrDefaultAsync(f => f.Id == id, ct);

    public async Task AddFavoriteAsync(FavoriteItem favorite, CancellationToken ct = default) => await db.FavoriteItems.AddAsync(favorite, ct);

    public Task RemoveFavoriteAsync(FavoriteItem favorite, CancellationToken ct = default)
    {
        db.FavoriteItems.Remove(favorite);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<PurchaseRecord>> GetPurchasesSinceAsync(Guid familyId, DateOnly since, CancellationToken ct = default) =>
        await db.PurchaseRecords.Where(p => p.FamilyId == familyId && p.BoughtOn >= since).ToListAsync(ct);

    public async Task AddPurchaseAsync(PurchaseRecord purchase, CancellationToken ct = default) => await db.PurchaseRecords.AddAsync(purchase, ct);

    public async Task RemovePurchasesOfItemAsync(Guid itemId, CancellationToken ct = default) =>
        db.PurchaseRecords.RemoveRange(await db.PurchaseRecords.Where(p => p.ItemId == itemId).ToListAsync(ct));

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}

internal sealed class CleaningRepository(AppDbContext db) : ICleaningRepository
{
    public async Task<IReadOnlyList<CleaningTask>> GetAsync(Guid familyId, CancellationToken ct = default) =>
        await db.CleaningTasks.Where(t => t.FamilyId == familyId).ToListAsync(ct);

    public Task<CleaningTask?> GetByIdAsync(Guid id, CancellationToken ct = default) => db.CleaningTasks.FirstOrDefaultAsync(t => t.Id == id, ct);

    public async Task AddAsync(CleaningTask task, CancellationToken ct = default) => await db.CleaningTasks.AddAsync(task, ct);

    public Task RemoveAsync(CleaningTask task, CancellationToken ct = default)
    {
        db.CleaningTasks.Remove(task);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}

internal sealed class PointRepository(AppDbContext db) : IPointRepository
{
    public async Task<IReadOnlyList<PointEntry>> GetAsync(Guid familyId, Guid memberId, CancellationToken ct = default) =>
        await db.PointEntries.Where(p => p.FamilyId == familyId && p.MemberId == memberId).ToListAsync(ct);

    public Task<PointEntry?> GetByIdAsync(Guid id, CancellationToken ct = default) => db.PointEntries.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<PointEntry?> FindBySourceAsync(Guid familyId, string sourceKey, CancellationToken ct = default) =>
        db.PointEntries.FirstOrDefaultAsync(p => p.FamilyId == familyId && p.SourceKey == sourceKey, ct);

    public async Task AddAsync(PointEntry entry, CancellationToken ct = default) => await db.PointEntries.AddAsync(entry, ct);

    public Task RemoveAsync(PointEntry entry, CancellationToken ct = default)
    {
        db.PointEntries.Remove(entry);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<StreakDay>> GetStreakDaysAsync(Guid memberId, CancellationToken ct = default) =>
        await db.StreakDays.Where(d => d.MemberId == memberId).ToListAsync(ct);

    public async Task AddStreakDayAsync(StreakDay day, CancellationToken ct = default) => await db.StreakDays.AddAsync(day, ct);

    public Task RemoveStreakDayAsync(StreakDay day, CancellationToken ct = default)
    {
        db.StreakDays.Remove(day);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}

internal sealed class RewardRepository(AppDbContext db) : IRewardRepository
{
    public async Task<IReadOnlyList<Reward>> GetRewardsAsync(Guid familyId, CancellationToken ct = default) =>
        await db.Rewards.Where(r => r.FamilyId == familyId).ToListAsync(ct);

    public Task<Reward?> GetRewardAsync(Guid id, CancellationToken ct = default) => db.Rewards.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task AddRewardAsync(Reward reward, CancellationToken ct = default) => await db.Rewards.AddAsync(reward, ct);

    public async Task RemoveRewardAsync(Reward reward, CancellationToken ct = default)
    {
        db.SavingGoals.RemoveRange(await db.SavingGoals.Where(g => g.RewardId == reward.Id).ToListAsync(ct));
        db.Rewards.Remove(reward);
    }

    public async Task<IReadOnlyList<Redemption>> GetRedemptionsAsync(Guid familyId, CancellationToken ct = default) =>
        await db.Redemptions.Where(r => r.FamilyId == familyId).ToListAsync(ct);

    public Task<Redemption?> GetRedemptionAsync(Guid id, CancellationToken ct = default) => db.Redemptions.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task AddRedemptionAsync(Redemption redemption, CancellationToken ct = default) => await db.Redemptions.AddAsync(redemption, ct);

    public Task<SavingGoal?> GetGoalAsync(Guid memberId, CancellationToken ct = default) =>
        db.SavingGoals.FirstOrDefaultAsync(g => g.MemberId == memberId, ct);

    public async Task AddGoalAsync(SavingGoal goal, CancellationToken ct = default) => await db.SavingGoals.AddAsync(goal, ct);

    public Task RemoveGoalAsync(SavingGoal goal, CancellationToken ct = default)
    {
        db.SavingGoals.Remove(goal);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
