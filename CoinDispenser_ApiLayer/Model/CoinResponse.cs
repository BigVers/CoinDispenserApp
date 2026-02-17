namespace CoinDispenser_ApiLayer.Model
{
    public class CoinResponse
    {
        public bool Success { get; set; }
        public required Dictionary<int, int> CoinCombination { get; set; }
        public int TotalCoins { get; set; }
        public int OriginalAmount { get; set; }
        public Guid CorrelationId { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    }
}
