using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CoinDispenser_InfrastructureLayer.Entities
{
    public class Transactions
    {
        [Key]
        public int TransactionId { get; set; }

        /// <summary>
        /// Timestamp when transaction occurred (UTC)
        /// </summary>
        [Required]
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// JSON array of coin denominations used
        /// Example: "[1,5,10,25]"
        /// </summary>
        [Required]
        [MaxLength(1000)]
        public string Denominations { get; set; } = string.Empty;

        /// <summary>
        /// Original amount to be dispensed
        /// </summary>
        [Required]
        public int Amount { get; set; }

        /// <summary>
        /// JSON object containing the result (denomination -> count mapping)
        /// Example: "{\"25\":2,\"10\":1,\"5\":0,\"1\":3}"
        /// </summary>
        [Required]
        [MaxLength(2000)]
        public string Result { get; set; } = string.Empty;

        /// <summary>
        /// Whether the calculation was successful
        /// </summary>
        [Required]
        public bool Success { get; set; } = true;

        /// <summary>
        /// Total number of coins in the result
        /// Denormalized for easy querying/reporting
        /// </summary>
        public int? TotalCoins { get; set; }

        /// <summary>
        /// Optional error message if calculation failed
        /// </summary>
        [MaxLength(500)]
        public string? ErrorMessage { get; set; }

        /// <summary>
        /// Correlation ID for tracking requests across systems
        /// </summary>
        public Guid? CorrelationId { get; set; }
    }
}
