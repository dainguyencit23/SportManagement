namespace SportManagement.DTOs.Pricing.Responses
{
    public class BookingPriceDetailDto
    {
        public string Description { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public double UnitPrice { get; set; }
        public double TotalPrice { get; set; }
    }
}

