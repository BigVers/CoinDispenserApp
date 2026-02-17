namespace CoinDispenser_ApiLayer.Model
{
    public class ErrorResponse
    {
        public required string Error { get; set; }
        public List<string>? Details { get; set; }
        public Guid CorrelationId { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    }
}
