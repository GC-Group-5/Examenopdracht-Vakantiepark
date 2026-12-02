using Vakantiepark.Shared.DTOs.Booking;

namespace Vakantiepark.Shared.DTOs.Reservations
{
    // US-48: reception fills in the fellow travellers' names and birth dates at the desk; dates and unit stay the same.
    public class StaffTravellersRequest
    {
        public List<TravellerRequest> CoTravellers { get; set; } = [];
    }
}
