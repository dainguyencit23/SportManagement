namespace SportManagement.DTOs.Fields
{
    public class FieldClosureResultDto
    {
        public int AffectedBookings { get; set; }
        public int OptionsOffered { get; set; }
        public int CancelledNoReplacement { get; set; }
        public int Failed { get; set; }
        public int AlreadyInRecovery { get; set; }
    }
}