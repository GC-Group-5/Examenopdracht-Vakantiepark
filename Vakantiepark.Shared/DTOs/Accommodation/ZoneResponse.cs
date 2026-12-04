namespace Vakantiepark.Shared.DTOs.Accommodation
{
    // US-31: a zone on the beheer screen; the same as the search option, plus how many accommodations it holds.
    public class ZoneResponse : ZoneOptionResponse
    {
        public int NumberOfAccommodations { get; set; }
    }
}
