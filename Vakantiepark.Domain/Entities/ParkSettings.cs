using Vakantiepark.Domain.Interfaces;

namespace Vakantiepark.Domain.Entities
{
    // Park-wide rules the beheerder can change (US-18). There is exactly one row.
    // The tourist tax has its own table because every rate has a start date (TouristTaxRate).
    public class ParkSettings : IEntity
    {
        public Guid Id { get; set; }
        public TimeOnly ArrivalTime { get; set; }
        public TimeOnly DepartureTime { get; set; }
        public TimeOnly CampingArrivalTime { get; set; }
        public TimeOnly CampingDepartureTime { get; set; }
        public int HighSeasonMinimumNights { get; set; }

        // Longest stay (US-52): HighSeasonMaximumNights when a night falls in a high season, otherwise MaximumNights.
        public int HighSeasonMaximumNights { get; set; }
        public int MaximumNights { get; set; }

        public decimal PetCleaningFee { get; set; }
        public decimal SecurityDeposit { get; set; }

        // Part of the total paid at booking, e.g. 20 (%).
        public decimal DepositPercentage { get; set; }

        // Cancellation rules (US-12):
        // - more than FreeCancellationDaysBeforeArrival days before arrival: everything is refunded;
        // - fewer than NoRefundDaysBeforeArrival days: the stay is not refunded, the tourist tax is;
        // - in between: the deposit is lost, the rest is refunded.
        public int FreeCancellationDaysBeforeArrival { get; set; }
        public int NoRefundDaysBeforeArrival { get; set; }

        // US-46: who books before the free-cancellation term pays the deposit this many days before arrival.
        public int DepositDueDaysBeforeArrival { get; set; }

        // US-46: the guest transfers the deposit to this account; there is no online payment.
        public string BankAccountNumber { get; set; } = string.Empty;
        public string BankAccountName { get; set; } = string.Empty;

        // US-59: the number guests call when the reception is closed.
        public string FaultPhoneNumber { get; set; } = string.Empty;

        // Swimming pool (US-22), in park time. Every day is split into swim slots of SwimSlotMinutes from
        // opening to closing; a new slot starts with SwimSlotDefaultCapacity places.
        public TimeOnly PoolOpensAt { get; set; }
        public TimeOnly PoolClosesAt { get; set; }
        public int SwimSlotMinutes { get; set; }
        public int SwimSlotDefaultCapacity { get; set; }

        // US-24: how long before a swim slot starts a guest may still cancel or move it, in minutes.
        public int SwimCancellationMinutesBeforeStart { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? DeletedAt { get; set; }
    }
}
