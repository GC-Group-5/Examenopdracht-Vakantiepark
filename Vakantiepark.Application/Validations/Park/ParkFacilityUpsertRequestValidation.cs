using Vakantiepark.Domain.Enums;
using Vakantiepark.Shared.DTOs.Park;

namespace Vakantiepark.Application.Validations.Park
{
    // US-28: the rules for the park information staff manages.
    public static class ParkFacilityUpsertRequestValidation
    {
        // Required fields and lengths are DataAnnotations on the request.
        public static void Validate(this ParkFacilityUpsertRequest request)
        {
            // Activities are dated and come from the agenda, not from this screen.
            if (!Enum.TryParse(request.Category, ignoreCase: false, out ParkFacilityCategory category) || category == ParkFacilityCategory.Activity)
                throw new ArgumentException("Kies een categorie: horeca, supermarkt of voorziening.");

            if (request.Days.Select(day => day.Day).Distinct().Count() < request.Days.Count)
                throw new ArgumentException("Elke weekdag mag maar één keer voorkomen.");

            foreach (FacilityDayRequest day in request.Days)
            {
                if (day.OpensAt is null != day.ClosesAt is null)
                    throw new ArgumentException($"Zet voor {DayName(day.Day)} beide tijden neer, of vink gesloten aan.");

                if (day.OpensAt is not null && day.OpensAt == day.ClosesAt)
                    throw new ArgumentException($"De openings- en sluitingstijd van {DayName(day.Day)} moeten verschillen.");
            }
        }

        private static string DayName(DayOfWeek day) => day switch
        {
            DayOfWeek.Monday => "maandag",
            DayOfWeek.Tuesday => "dinsdag",
            DayOfWeek.Wednesday => "woensdag",
            DayOfWeek.Thursday => "donderdag",
            DayOfWeek.Friday => "vrijdag",
            DayOfWeek.Saturday => "zaterdag",
            _ => "zondag",
        };
    }
}
