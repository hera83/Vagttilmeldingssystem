namespace web.ViewModels.Events;

/// <summary>Formularen Ret begivenhed. Felterne står i <see cref="EventFormViewModel"/>.</summary>
public class EditEventsViewModel : EventFormViewModel
{
    /// <summary>Kun til visning (links). Id'et kommer fra routen.</summary>
    public Guid Id { get; set; }
}
