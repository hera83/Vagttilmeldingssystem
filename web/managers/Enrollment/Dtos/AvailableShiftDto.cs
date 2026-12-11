using web.Repositories.Assignments.Dtos;
using web.Repositories.Shifts.Dtos;

namespace web.Managers.Enrollment.Dtos;

/// <summary>
/// En åben vagt med antal besatte pladser, om den indloggede bruger allerede er på, og om den ligger i samme tidsrum
/// som en af brugerens egne vagter (step 28).
/// </summary>
public class AvailableShiftDto
{
    public OpenShiftDto Shift { get; set; } = new();
    public int Taken { get; set; }
    public bool IsMine { get; set; }
    public int Free => Math.Max(0, Shift.Capacity - Taken);

    /// <summary>Brugerens egen aktive vagt (i en hvilken som helst begivenhed), der ligger i samme tidsrum, eller null.</summary>
    public MyShiftDto? OverlapsWith { get; set; }

    /// <summary>Kan brugeren vælge vagten? Kun visning: bookingkernen afgør det ved tilmeldingen.</summary>
    public bool CanSelect => !IsMine && Free > 0 && OverlapsWith is null;
}
