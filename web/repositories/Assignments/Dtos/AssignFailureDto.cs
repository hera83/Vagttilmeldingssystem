namespace web.Repositories.Assignments.Dtos;

public class AssignFailureDto
{
    public Guid ShiftId { get; set; }
    public AssignFailureReason Reason { get; set; }

    /// <summary>Ved <see cref="AssignFailureReason.Overlap"/>: den vagt, der ligger i samme tidsrum (brugerens egen eller en anden af de valgte).</summary>
    public OverlapShiftDto? OverlapsWith { get; set; }
}
