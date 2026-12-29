using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using VoresFamilie.Application;

namespace VoresFamilie.Api;

public static class PointEndpoints
{
    public static void MapPointEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/points").RequireAuthorization().WithTags("Points");

        g.MapGet("/", async (Guid? memberId, ClaimsPrincipal p, UserManager<IdentityUser> u, PointService s, CancellationToken ct) =>
            await s.GetAccountAsync(u.GetUserId(p)!, memberId, ct))
            .WithName("GetPointAccount").Produces<PointAccountDto>();

        g.MapPost("/praise", async (GivePraiseRequest r, ClaimsPrincipal p, UserManager<IdentityUser> u, PointService s, CancellationToken ct) =>
            Results.Ok(await s.GivePraiseAsync(u.GetUserId(p)!, r, ct)))
            .WithName("GivePraise").Produces<PointAccountDto>();

        g.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal p, UserManager<IdentityUser> u, PointService s, CancellationToken ct) =>
        { await s.RevokeAsync(u.GetUserId(p)!, id, ct); return Results.NoContent(); })
            .WithName("RevokePoints").Produces(204);
    }
}
