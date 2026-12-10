namespace web.Data.Models;

/// <summary>Hvem en begivenhed er til: alle brugere, eller kun de udvalgte grupper og brugere.</summary>
public enum EventAudience
{
    /// <summary>Alle brugere kan se begivenhedens åbne vagter. Standard, også for eksisterende begivenheder.</summary>
    Everyone,

    /// <summary>Kun brugere i de valgte grupper og de valgte enkeltbrugere kan se de åbne vagter.</summary>
    Selected
}
