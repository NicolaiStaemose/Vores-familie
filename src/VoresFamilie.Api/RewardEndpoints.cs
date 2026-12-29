using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using VoresFamilie.Application;

namespace VoresFamilie.Api;

public static class RewardEndpoints
{
    public static void MapRewardEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/rewards").RequireAuthorization().WithTags("Rewards");

        g.MapGet("/", async (ClaimsPrincipal p, UserManager<IdentityUser> u, RewardService s, CancellationToken ct) =>
            await s.GetAsync(u.GetUserId(p)!, ct))
            .WithName("GetRewards").Produces<RewardOverviewDto>();

        g.MapPost("/", async (SaveRewardRequest r, ClaimsPrincipal p, UserManager<IdentityUser> u, RewardService s, CancellationToken ct) =>
            Results.Ok(await s.CreateAsync(u.GetUserId(p)!, r, ct)))
            .WithName("CreateReward").Produces<RewardDto>();

        g.MapPut("/{id:guid}", async (Guid id, SaveRewardRequest r, ClaimsPrincipal p, UserManager<IdentityUser> u, RewardService s, CancellationToken ct) =>
            Results.Ok(await s.UpdateAsync(u.GetUserId(p)!, id, r, ct)))
            .WithName("UpdateReward").Produces<RewardDto>();

        g.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal p, UserManager<IdentityUser> u, RewardService s, CancellationToken ct) =>
        { await s.DeleteAsync(u.GetUserId(p)!, id, ct); return Results.NoContent(); })
            .WithName("DeleteReward").Produces(204);

        g.MapPut("/goal", async (SetGoalRequest r, ClaimsPrincipal p, UserManager<IdentityUser> u, RewardService s, CancellationToken ct) =>
        { await s.SetGoalAsync(u.GetUserId(p)!, r.RewardId, ct); return Results.NoContent(); })
            .WithName("SetSavingGoal").Produces(204);

        g.MapPost("/{id:guid}/redeem", async (Guid id, ClaimsPrincipal p, UserManager<IdentityUser> u, RewardService s, CancellationToken ct) =>
        { await s.RedeemAsync(u.GetUserId(p)!, id, ct); return Results.NoContent(); })
            .WithName("RedeemReward").Produces(204);

        g.MapPut("/redemptions/{id:guid}", async (Guid id, DecideRedemptionRequest r, ClaimsPrincipal p, UserManager<IdentityUser> u, RewardService s, CancellationToken ct) =>
        { await s.DecideAsync(u.GetUserId(p)!, id, r.Approve, ct); return Results.NoContent(); })
            .WithName("DecideRedemption").Produces(204);
    }
}
