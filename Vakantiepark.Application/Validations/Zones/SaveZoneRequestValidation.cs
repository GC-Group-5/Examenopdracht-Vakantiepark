using Vakantiepark.Application.Validations.AccommodationSearch;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Shared.DTOs.Accommodation;

namespace Vakantiepark.Application.Validations.Zones
{
    public static class SaveZoneRequestValidation
    {
        // Required name and its length are DataAnnotations on the request; the category is read like in the search.
        public static AccommodationCategory ValidateCategory(this SaveZoneRequest request)
            => AccommodationSearchValidation.ParseCategory(request.Category)
                ?? throw new ArgumentException(AccommodationSearchValidation.CategoryMessage);
    }
}
