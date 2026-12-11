namespace web.ViewModels.Signup;

public class SignupShiftRowViewModel
{
    public Guid ShiftId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string EventName { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string DateText { get; set; } = string.Empty;
    public string TimeText { get; set; } = string.Empty;
    public int Free { get; set; }
    public int Capacity { get; set; }
    public bool IsMine { get; set; }
    public bool IsFull => !IsMine && Free == 0;
    public bool Selected { get; set; }

    /// <summary>"Samme tidsrum som din vagt …", når vagten overlapper en af brugerens egne vagter (step 28), ellers null.</summary>
    public string? OverlapText { get; set; }

    public bool IsBusy => !IsMine && OverlapText is not null;
    public bool CanSelect => !IsMine && !IsFull && !IsBusy;

    /// <summary>Vagtens start og slut i millisekunder siden 1970 (UTC), så signup.js kan spærre valgte vagter i samme tidsrum.</summary>
    public long StartMs { get; set; }
    public long EndMs { get; set; }
}
