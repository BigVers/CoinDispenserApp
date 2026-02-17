using System.ComponentModel.DataAnnotations;

namespace CoinDispenser_ApiLayer.Model
{
    public class CoinRequest
    {
        [Required]
        [MinLength(1, ErrorMessage = "At least one denomination is required.")]
        public required int[] Denominations { get; set; }

        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "Amount must be a positive integer")]
        public int Amount { get; set; }
    }
}
