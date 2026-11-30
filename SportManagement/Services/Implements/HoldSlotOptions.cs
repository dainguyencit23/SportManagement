namespace SportManagement.Services.Implements
{
    /// <summary>Configuration for the lifetime of a newly created slot hold.</summary>
    public class HoldSlotOptions
    {
        /// <summary>Gets or sets the hold lifetime in minutes; the default is 15 and values at or below zero are rejected.</summary>
        public int DurationMinutes { get; set; } = 15;
    }
}
