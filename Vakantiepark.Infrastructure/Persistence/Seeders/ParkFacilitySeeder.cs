using Microsoft.EntityFrameworkCore;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;

namespace Vakantiepark.Infrastructure.Persistence.Seeders
{
    // Start data for the park information in the PWA (US-20), with opening times per weekday (US-28).
    // Test data from the park's information file; the client has not supplied real photos yet, so all use the template photo.
    public static class ParkFacilitySeeder
    {
        private const string PhotoUrl = "img/placeholder-image.svg";
        private const string ParkTimeZoneId = "Europe/Amsterdam";

        public static async Task SeedParkFacilitiesAsync(this ApplicationDBContext context, CancellationToken cancellationToken = default)
        {
            DateTime now = DateTime.UtcNow;

            // US-28: facilities from before the weekday times have no times at all, so they would all show as closed.
            // They are replaced once by the information file; deleted ones count too, so a removed facility never comes back.
            if (!await context.ParkFacilities.AnyAsync(facility => facility.Category != ParkFacilityCategory.Activity && facility.OpeningTimes.Any(), cancellationToken))
            {
                await context.ParkFacilities
                    .Where(facility => facility.Category != ParkFacilityCategory.Activity && facility.DeletedAt == null)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(facility => facility.DeletedAt, now), cancellationToken);
                context.ParkFacilities.AddRange(BuildFacilities(now));
            }

            // Activities are dated, so a new set is added whenever none is upcoming; the agenda is never empty in a demo.
            if (!await context.ParkFacilities.AnyAsync(facility => facility.Category == ParkFacilityCategory.Activity && facility.EndsAt > now, cancellationToken))
                context.ParkFacilities.AddRange(BuildActivities(now));

            await context.SaveChangesAsync(cancellationToken);
        }

        // US-28: every weekday gets a row, also the closed ones, so staff can edit any day; times are park times.
        public static List<ParkFacility> BuildFacilities(DateTime now) =>
        [
            Facility("Parkmarkt D'r op Uut", "Boodschappen, verse broodjes en alles wat je tijdens je verblijf bent vergeten.", ParkFacilityCategory.Supermarket, "Naast de receptie",
                "Broodjes voor de volgende ochtend bestellen tot 20:00; ze liggen vanaf 08:00 klaar bij de bakkerijbalie.", now,
                [Open(DayOfWeek.Monday, 8, 0, 19, 0), Open(DayOfWeek.Tuesday, 8, 0, 19, 0), Open(DayOfWeek.Wednesday, 8, 0, 19, 0), Open(DayOfWeek.Thursday, 8, 0, 19, 0), Open(DayOfWeek.Friday, 8, 0, 20, 0), Open(DayOfWeek.Saturday, 8, 0, 20, 0), Open(DayOfWeek.Sunday, 8, 0, 18, 0)]),
            Facility("Umami House", "Asian Fusion, all you can eat: kleine gerechten in meerdere rondes.", ParkFacilityCategory.FoodAndDrink, "Parkcentrum",
                "De keuken neemt de laatste bestellingen aan om 21:30 uur.", now,
                [Closed(DayOfWeek.Monday), Open(DayOfWeek.Tuesday, 17, 0, 22, 0), Open(DayOfWeek.Wednesday, 17, 0, 22, 0), Open(DayOfWeek.Thursday, 17, 0, 22, 0), Open(DayOfWeek.Friday, 16, 30, 22, 30), Open(DayOfWeek.Saturday, 16, 30, 22, 30), Open(DayOfWeek.Sunday, 17, 0, 22, 0)]),
            Facility("La Quercia", "Italiaans familierestaurant: à la carte dineren of pizza afhalen.", ParkFacilityCategory.FoodAndDrink, "Parkcentrum",
                "De keuken sluit ongeveer 30 minuten voor sluitingstijd.", now,
                [Open(DayOfWeek.Monday, 17, 0, 21, 30), Open(DayOfWeek.Tuesday, 17, 0, 21, 30), Closed(DayOfWeek.Wednesday), Open(DayOfWeek.Thursday, 17, 0, 21, 30), Open(DayOfWeek.Friday, 16, 30, 22, 0), Open(DayOfWeek.Saturday, 16, 30, 22, 0), Open(DayOfWeek.Sunday, 16, 30, 21, 30)]),
            Facility("Receptie", "Voor vragen, sleutels en informatie over het park.", ParkFacilityCategory.Facility, "Bij de ingang",
                "Buiten de openingstijden is een storingsnummer beschikbaar.", now,
                [Open(DayOfWeek.Monday, 8, 30, 18, 0), Open(DayOfWeek.Tuesday, 8, 30, 18, 0), Open(DayOfWeek.Wednesday, 8, 30, 18, 0), Open(DayOfWeek.Thursday, 8, 30, 18, 0), Open(DayOfWeek.Friday, 8, 0, 20, 0), Open(DayOfWeek.Saturday, 8, 30, 18, 0), Open(DayOfWeek.Sunday, 9, 0, 17, 0)]),
            Facility("Multifunctioneel sportveld", "Voetballen, basketballen, volleyballen en trefballen.", ParkFacilityCategory.Facility, "Centraal op het park", null, now, Daily(8, 0, 22, 0)),
            Facility("Grote buitenspeeltuin", "Klimtoestellen, glijbanen, schommels, een kabelbaan en een stuk voor de kleinsten.", ParkFacilityCategory.Facility, "Parkcentrum", null, now, Daily(8, 0, 21, 0)),
            Facility("Indoor speelzolder", "Overdekt spelen bij slecht weer, boven het activiteitencentrum.", ParkFacilityCategory.Facility, "Boven het activiteitencentrum", null, now,
                [Open(DayOfWeek.Monday, 9, 0, 18, 0), Open(DayOfWeek.Tuesday, 9, 0, 18, 0), Open(DayOfWeek.Wednesday, 9, 0, 18, 0), Open(DayOfWeek.Thursday, 9, 0, 18, 0), Open(DayOfWeek.Friday, 9, 0, 20, 0), Open(DayOfWeek.Saturday, 9, 0, 20, 0), Open(DayOfWeek.Sunday, 9, 0, 18, 0)]),
            Facility("Pannakooi", "Kleine pannakooi naast het sportveld, vrij toegankelijk.", ParkFacilityCategory.Facility, "Naast het sportveld", null, now, Daily(8, 0, 22, 0)),
            Facility("Fietsverhuur", "Stadsfietsen, kinderfietsen en elektrische fietsen bij de receptie.", ParkFacilityCategory.Facility, "Bij de receptie", "Voor elektrische fietsen wordt reserveren aanbevolen.", now,
                [Open(DayOfWeek.Monday, 8, 30, 18, 0), Open(DayOfWeek.Tuesday, 8, 30, 18, 0), Open(DayOfWeek.Wednesday, 8, 30, 18, 0), Open(DayOfWeek.Thursday, 8, 30, 18, 0), Open(DayOfWeek.Friday, 8, 0, 20, 0), Open(DayOfWeek.Saturday, 8, 30, 18, 0), Open(DayOfWeek.Sunday, 9, 0, 17, 0)]),
            Facility("Waterspeelplaats", "Spelen met waterpompen, goten en kleine fonteinen naast de grote speeltuin.", ParkFacilityCategory.Facility, "Naast de grote speeltuin", "Alleen geopend tijdens de warmere maanden.", now, ClosedAll()),
        ];

        // Times are Dutch park times, stored as UTC like every other DateTime.
        public static List<ParkFacility> BuildActivities(DateTime now)
        {
            TimeZoneInfo parkTimeZone = TimeZoneInfo.FindSystemTimeZoneById(ParkTimeZoneId);
            DateTime parkToday = TimeZoneInfo.ConvertTimeFromUtc(now, parkTimeZone).Date;
            DateTime ParkTimeToUtc(int days, int hour, int minute) => TimeZoneInfo.ConvertTimeToUtc(parkToday.AddDays(days).AddHours(hour).AddMinutes(minute), parkTimeZone);

            return
            [
                Activity("Speurtocht door het bos", "Zoek de aanwijzingen en vind de schat. Voor kinderen van 6 tot 12 jaar.", "Start bij de speeltuin", ParkTimeToUtc(1, 10, 0), 90, now),
                Activity("Bingoavond", "Gezellige bingo met mooie prijzen voor jong en oud.", "Parkcentrum", ParkTimeToUtc(2, 19, 30), 120, now),
                Activity("Fietstocht door de Achterhoek", "Een rustige tocht van 25 km met een gids. Fietsen te huur bij de receptie.", "Start bij de receptie", ParkTimeToUtc(4, 13, 0), 180, now),
            ];
        }

        private static ParkFacility Facility(string name, string description, ParkFacilityCategory category, string location, string? extraRule, DateTime now, FacilityOpeningTime[] times)
            => new() { Id = Guid.NewGuid(), Name = name, Description = description, Category = category, Location = location, PhotoUrl = PhotoUrl, ExtraRule = extraRule, CreatedAt = now, OpeningTimes = times.ToList() };

        private static FacilityOpeningTime Open(DayOfWeek day, int openHour, int openMinute, int closeHour, int closeMinute)
            => new() { Day = day, OpensAt = new TimeOnly(openHour, openMinute), ClosesAt = new TimeOnly(closeHour, closeMinute) };

        private static FacilityOpeningTime Closed(DayOfWeek day)
            => new() { Day = day };

        private static FacilityOpeningTime[] Daily(int openHour, int openMinute, int closeHour, int closeMinute)
            => Enum.GetValues<DayOfWeek>()
                .Select(day => Open(day, openHour, openMinute, closeHour, closeMinute))
                .ToArray();

        private static FacilityOpeningTime[] ClosedAll()
            => Enum.GetValues<DayOfWeek>()
                .Select(Closed)
                .ToArray();

        private static ParkFacility Activity(string name, string description, string location, DateTime startsAt, int minutes, DateTime now)
            => new() { Id = Guid.NewGuid(), Name = name, Description = description, Category = ParkFacilityCategory.Activity, Location = location, PhotoUrl = PhotoUrl, StartsAt = startsAt, EndsAt = startsAt.AddMinutes(minutes), CreatedAt = now };
    }
}
