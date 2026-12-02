namespace Vakantiepark.Shared.DTOs.Swimming
{
    // US-24: the guest's swim reservations, upcoming and past apart, each sorted by date and time.
    public class MySwimReservationsResponse
    {
        public List<MySwimReservationResponse> Upcoming { get; set; } = [];
        public List<MySwimReservationResponse> Past { get; set; } = [];
    }
}
