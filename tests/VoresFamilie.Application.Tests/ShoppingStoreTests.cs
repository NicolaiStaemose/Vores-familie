using VoresFamilie.Application;
using VoresFamilie.Domain;

namespace VoresFamilie.Application.Tests;

public class ShoppingStoreTests
{
    private static SaveShoppingItemRequest Item(string name, string? store = null, decimal? price = null) =>
        new(name, null, ShoppingCategory.Other, true, store, price);

    [Fact]
    public async Task Store_and_offer_price_are_saved_and_can_be_removed_again()
    {
        var env = new PushEnv();
        var service = new ShoppingService(env.Base.Families, env.ShoppingRepo, env.Base.Time);

        var added = await service.AddAsync(PushEnv.Admin, Item("Kaffe", " Netto ", 39.954m));
        Assert.Equal(("Netto", 39.95m), (added.Store, added.Price));

        var changed = await service.UpdateAsync(PushEnv.Admin, added.Id, Item("Kaffe", ""));
        Assert.Null(changed.Store);
        Assert.Null(changed.Price);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(100001)]
    public async Task A_price_out_of_range_is_refused(int price)
    {
        var env = new PushEnv();
        var service = new ShoppingService(env.Base.Families, env.ShoppingRepo, env.Base.Time);

        await Assert.ThrowsAsync<DomainException>(() => service.AddAsync(PushEnv.Admin, Item("Kaffe", price: price)));
    }

    [Fact]
    public async Task A_regular_item_remembers_its_store_but_not_the_offer_price()
    {
        var env = new PushEnv();
        var service = new ShoppingService(env.Base.Families, env.ShoppingRepo, env.Base.Time);
        var favorite = await service.AddFavoriteAsync(PushEnv.Admin, Item("Rugbrød", "Rema 1000", 12m));

        await service.AddFavoriteToListAsync(PushEnv.Admin, favorite.Id);

        var item = Assert.Single(await service.ListAsync(PushEnv.Admin));
        Assert.Equal("Rema 1000", item.Store);
        Assert.Null(item.Price);
    }
}
