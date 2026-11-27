namespace SportManagement.DTOs.Pricing.Responses
{
    public class BookingPriceDto
    {
        public decimal SlotPrice { get; set; }
        public decimal ServicePrice { get; set; }
        public decimal TotalPrice { get; set; }
        public List<BookingPriceDetailDto> Details { get; set; } = new();
    }
}

