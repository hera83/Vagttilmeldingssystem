namespace web.Repositories.Assignments.Dtos;

/// <summary>
/// En aktiv vagt hos en bruger, der ligger i samme tidsrum som en anden vagt (step 28). Bruges i fejlen
/// <see cref="AssignFailureReason.Overlap"/> og til at vise "Optaget" ved administratorens tildeling.
/// </summary>
public class OverlapShiftDto
{
    public Guid UserId { get; set; }
    public Guid ShiftId { get; set; }
    public string Title { get; set; } = string.Empty;
    public Guid EventId { get; set; }
    public string EventName { get; set; } = string.Empty;
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
}
