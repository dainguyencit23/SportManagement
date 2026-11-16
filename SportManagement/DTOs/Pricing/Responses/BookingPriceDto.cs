namespace SportManagement.DTOs.Pricing.Responses
{
    public class BookingPriceDto
    {
        public double SlotPrice { get; set; }
        public double ServicePrice { get; set; }
        public double TotalPrice { get; set; }
        public List<BookingPriceDetailDto> Details { get; set; } = new();
    }
}

