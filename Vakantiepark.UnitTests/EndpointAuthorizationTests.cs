using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Vakantiepark.API.Controllers;
using Vakantiepark.Shared.Constants;
using Xunit;

namespace Vakantiepark.UnitTests
{
    // US-35: reads every [Authorize] in the API, so a new endpoint that lets cleaners or guests in fails here.
    public class EndpointAuthorizationTests
    {
        // A bare [Authorize] admits every logged-in user, guests and cleaners included; only these may use it.
        private static readonly string[] EndpointsForEveryLoggedInUser = [$"{nameof(AuthController)}.{nameof(AuthController.GetCurrentUser)}"];

        // US-32: the cleaning overview is the only part of the API that is meant for cleaners.
        private static readonly string[] EndpointsForCleaners =
        [
            nameof(CleaningController),
            $"{nameof(CleaningController)}.{nameof(CleaningController.StartAsync)}",
            $"{nameof(CleaningController)}.{nameof(CleaningController.FinishAsync)}",
        ];

        private static List<(string Endpoint, AuthorizeAttribute Attribute)> AuthorizeAttributes()
        {
            List<(string Endpoint, AuthorizeAttribute Attribute)> result = [];
            IEnumerable<Type> controllers = typeof(AuthController).Assembly.GetTypes()
                .Where(type => typeof(ControllerBase).IsAssignableFrom(type) && !type.IsAbstract);

            foreach (Type controller in controllers)
            {
                result.AddRange(controller.GetCustomAttributes<AuthorizeAttribute>().Select(attribute => (controller.Name, attribute)));

                foreach (MethodInfo action in controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                    result.AddRange(action.GetCustomAttributes<AuthorizeAttribute>().Select(attribute => ($"{controller.Name}.{action.Name}", attribute)));
            }

            return result;
        }

        [Fact]
        public void RoleRestrictedEndpoints_NeverAdmitSchoonmaker()
        {
            List<string> admittingCleaners = AuthorizeAttributes()
                .Where(entry => entry.Attribute.Roles is not null && entry.Attribute.Roles.Split(',').Contains(Roles.Schoonmaker))
                .Select(entry => entry.Endpoint)
                .Where(endpoint => !EndpointsForCleaners.Contains(endpoint))
                .ToList();

            Assert.Empty(admittingCleaners);
        }

        [Fact]
        public void AuthorizeWithoutRoles_OnlyOnEndpointsForEveryLoggedInUser()
        {
            List<string> withoutRoles = AuthorizeAttributes()
                .Where(entry => string.IsNullOrWhiteSpace(entry.Attribute.Roles))
                .Select(entry => entry.Endpoint)
                .Where(endpoint => !EndpointsForEveryLoggedInUser.Contains(endpoint))
                .ToList();

            Assert.Empty(withoutRoles);
        }

        [Fact]
        public void MaintenancePeriods_OnlyForStaff()
        {
            AuthorizeAttribute? attribute = typeof(MaintenancePeriodsController).GetCustomAttribute<AuthorizeAttribute>();

            Assert.Equal(Roles.Staff, attribute?.Roles);
        }

        // US-28: guests read the park information without logging in; only staff change it.
        [Theory]
        [InlineData(nameof(ParkFacilityController.CreateAsync))]
        [InlineData(nameof(ParkFacilityController.UpdateAsync))]
        [InlineData(nameof(ParkFacilityController.DeleteAsync))]
        public void ParkFacilityChanges_OnlyForStaff(string action)
        {
            AuthorizeAttribute? attribute = typeof(ParkFacilityController).GetMethod(action)?.GetCustomAttribute<AuthorizeAttribute>();

            Assert.Equal(Roles.Staff, attribute?.Roles);
        }

        [Fact]
        public void Reservations_OnlyForStaff()
        {
            AuthorizeAttribute? attribute = typeof(ReservationsController).GetCustomAttribute<AuthorizeAttribute>();

            Assert.Equal(Roles.Staff, attribute?.Roles);
        }

        [Fact]
        public void Occupancy_OnlyForStaff()
        {
            AuthorizeAttribute? attribute = typeof(OccupancyController).GetCustomAttribute<AuthorizeAttribute>();

            Assert.Equal(Roles.Staff, attribute?.Roles);
        }

        // US-32 and PR #127: the cleaner and the beheerder see the cleaning; a medewerker does not.
        [Fact]
        public void Cleaning_ForBeheerderAndSchoonmaker()
        {
            AuthorizeAttribute? attribute = typeof(CleaningController).GetCustomAttribute<AuthorizeAttribute>();

            Assert.Equal(Roles.CleanerPageAccess, attribute?.Roles);
        }

        // The beheerder may look along, but only a cleaner starts or finishes a cleaning.
        [Theory]
        [InlineData(nameof(CleaningController.StartAsync))]
        [InlineData(nameof(CleaningController.FinishAsync))]
        public void CleaningStartAndFinish_OnlyForSchoonmaker(string action)
        {
            AuthorizeAttribute? attribute = typeof(CleaningController).GetMethod(action)?.GetCustomAttribute<AuthorizeAttribute>();

            Assert.Equal(Roles.Schoonmaker, attribute?.Roles);
        }

        // US-18: a medewerker may not change prices or park rules, so this controller is for the beheerder only.
        [Fact]
        public void ParkSettings_OnlyForBeheerder()
        {
            AuthorizeAttribute? attribute = typeof(ParkSettingsController).GetCustomAttribute<AuthorizeAttribute>();

            Assert.Equal(Roles.Beheerder, attribute?.Roles);
        }

        // US-29: only the beheerder creates and blocks staff accounts.
        [Fact]
        public void Users_OnlyForBeheerder()
        {
            AuthorizeAttribute? attribute = typeof(UserController).GetCustomAttribute<AuthorizeAttribute>();

            Assert.Equal(Roles.Beheerder, attribute?.Roles);
        }

        // US-31: only the beheerder manages zones; a medewerker gets 403.
        [Fact]
        public void Zones_OnlyForBeheerder()
        {
            AuthorizeAttribute? attribute = typeof(ZoneController).GetCustomAttribute<AuthorizeAttribute>();

            Assert.Equal(Roles.Beheerder, attribute?.Roles);
        }

        [Fact]
        public void SwimManagement_OverviewIsForStaffAndCapacityChangesOnlyForBeheerder()
        {
            AuthorizeAttribute? controller = typeof(SwimManagementController).GetCustomAttribute<AuthorizeAttribute>();
            AuthorizeAttribute? action = typeof(SwimManagementController)
                .GetMethod(nameof(SwimManagementController.UpdateCapacityAsync))
                ?.GetCustomAttribute<AuthorizeAttribute>();
            AuthorizeAttribute? cancelAction = typeof(SwimManagementController)
                .GetMethod(nameof(SwimManagementController.CancelReservationAsync))
                ?.GetCustomAttribute<AuthorizeAttribute>();

            Assert.Equal(Roles.Staff, controller?.Roles);
            Assert.Equal(Roles.Beheerder, action?.Roles);
            Assert.Equal(Roles.Beheerder, cancelAction?.Roles);
        }

        [Fact]
        public void SwimmingAvailability_IsForGuestsOnly()
        {
            AuthorizeAttribute? controller = typeof(SwimSlotController).GetCustomAttribute<AuthorizeAttribute>();

            Assert.Equal(Roles.Gast, controller?.Roles);
        }
    }
}
