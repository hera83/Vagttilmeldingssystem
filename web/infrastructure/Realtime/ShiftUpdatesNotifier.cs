using Microsoft.AspNetCore.SignalR;
using web.Repositories.Events.Interfaces;

namespace web.Infrastructure.Realtime;

/// <summary>
/// Beskeder til klienterne (kun id'er, aldrig titler eller persondata):
///   shiftsOpened   { eventId }            begivenhedens målgruppe (alle, eller de udvalgte), når vagter er åbnet
///   shiftsChanged  { eventId, shiftIds }  begivenhedens målgruppe, kun for åbne vagter (pladser taget/ledige, tid ændret)
///   eventChanged   { eventId }            kun administratorer, også for kladder
///   myShiftsChanged {}                    kun de berørte brugere
/// </summary>
public class ShiftUpdatesNotifier(
    IHubContext<ShiftsHub> hubContext,
    IServiceScopeFactory scopeFactory,
    ILogger<ShiftUpdatesNotifier> logger) : IShiftUpdatesNotifier
{
    public async Task PublishAsync(ShiftUpdate update, CancellationToken cancellationToken = default)
    {
        try
        {
            if (update.IsPublic)
            {
                // Signalet går kun til dem, der må se begivenhedens åbne vagter. Er begivenheden til udvalgte,
                // får andre aldrig begivenhedens eller vagternes id'er.
                var audience = await GetAudienceAsync(update, cancellationToken);
                var client = audience is null ? hubContext.Clients.All : hubContext.Clients.Users(audience);
                if (audience is null || audience.Count > 0)
                {
                    if (update.Opened)
                    {
                        await client.SendAsync("shiftsOpened", new { eventId = update.EventId }, cancellationToken);
                    }
                    else
                    {
                        await client.SendAsync("shiftsChanged", new { eventId = update.EventId, shiftIds = update.ShiftIds }, cancellationToken);
                    }
                }
            }

            await hubContext.Clients.Group(ShiftsHub.AdminGroup).SendAsync("eventChanged", new { eventId = update.EventId }, cancellationToken);

            if (update.AffectedUserIds.Count > 0)
            {
                await hubContext.Clients.Users(update.AffectedUserIds.Select(x => x.ToString()).ToList())
                    .SendAsync("myShiftsChanged", new { }, cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Realtid er "best effort": siderne henter friske data ved genforbindelse og genindlæsning.
            logger.LogWarning(ex, "Realtime update for event {EventId} could not be sent", update.EventId);
        }
    }

    /// <summary>Modtagerne som bruger-id'er (tekst), eller <c>null</c> = alle indloggede.</summary>
    private async Task<List<string>?> GetAudienceAsync(ShiftUpdate update, CancellationToken cancellationToken)
    {
        if (update.AlsoNotifyEveryone)
        {
            return null;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var eventRepository = scope.ServiceProvider.GetRequiredService<IEventRepository>();
        var userIds = await eventRepository.GetAudienceUserIdsAsync(update.EventId, cancellationToken);
        return userIds?.Concat(update.AlsoNotifyUserIds).Distinct().Select(x => x.ToString()).ToList();
    }
}
