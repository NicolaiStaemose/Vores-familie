using VoresFamilie.Domain;

namespace VoresFamilie.Application;

/// <summary>Tells the adults' phones that a child is waiting for a reward.</summary>
public sealed class RewardNotifier(IPushRepository push, IPushSender sender)
{
    public async Task RequestedAsync(Family family, string childName, Redemption request, CancellationToken ct = default)
    {
        if (!sender.IsConfigured) return;
        var message = new PushMessage($"{childName} vil indløse en belønning",
            $"{request.Icon} {request.Name} · {request.Price} point", "/beloninger");
        foreach (var userId in family.Members.Where(PointRules.CanManage).Select(m => m.UserId).OfType<string>())
            await PushDispatcher.SendToUserAsync(push, sender, userId, message, ct);
    }
}
