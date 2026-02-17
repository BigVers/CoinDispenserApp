using CoinDispenser_BusinessLayer.Interfaces;
using CoinDispenser_InfrastructureLayer.DbContext;
using CoinDispenser_InfrastructureLayer.Entities;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace CoinDispenser_BusinessLayer.Services
{
    /// <summary>
    /// Service for calculating minimum coins needed for a given amount and set of denominations.
    /// </summary>
    public class CoinDispenserService : ICoinDispenserService
    {
        private readonly CoinDispenserDbContext _dbContext;
        private readonly ILogger<CoinDispenserService> _logger;
        public CoinDispenserService(CoinDispenserDbContext dbContext, ILogger<CoinDispenserService> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }
        /// <summary>
        /// Calculates the minimum number of coins needed for a given amount and set of denominations.
        /// </summary>
        /// <param name="denominations"></param>
        /// <param name="amount"></param>
        /// <param name="correlationId"></param>
        /// <returns></returns>
        public async Task<Dictionary<int, int>> CalculateMinimumCoins(
           int[] denominations,
           int amount,
           Guid? correlationId = null)
        {
            _logger.LogInformation(
                "Calculating minimum coins. CorrelationId={CorrelationId}, " +
                "Amount={Amount}, Denominations={Denominations}",
                correlationId ?? Guid.NewGuid(),
                amount,
                string.Join(",", denominations));

            try
            {
                // Validate inputs
                ValidateInputs(denominations, amount);

                // Dynamic programming approach for optimal solution
                // dp[i] represents minimum coins needed for amount i
                int[] dp = new int[amount + 1];
                int[] coinUsed = new int[amount + 1];

                // Initialize with "impossible" value
                Array.Fill(dp, int.MaxValue);
                dp[0] = 0; // Base case: 0 amount needs 0 coins

                // Build up solutions for each amount from 1 to target
                for (int currentAmount = 1; currentAmount <= amount; currentAmount++)
                {
                    foreach (int coin in denominations)
                    {
                        // Can we use this coin for current amount?
                        if (coin <= currentAmount && dp[currentAmount - coin] != int.MaxValue)
                        {
                            // Would using this coin give us fewer total coins?
                            if (dp[currentAmount - coin] + 1 < dp[currentAmount])
                            {
                                dp[currentAmount] = dp[currentAmount - coin] + 1;
                                coinUsed[currentAmount] = coin;
                            }
                        }
                    }
                }

                // Check if solution exists
                if (dp[amount] == int.MaxValue)
                {
                    var errorMessage = $"Cannot make exact change for amount {amount} with given denominations";
                    _logger.LogWarning(
                        "No solution found. CorrelationId={CorrelationId}, Amount={Amount}, Denominations={Denominations}",
                        correlationId ?? Guid.NewGuid(),
                        amount,
                        string.Join(",", denominations));

                    // Save failed transaction
                   await  SaveTransactionAsync(
                        amount,
                        denominations,
                        null,
                        correlationId,
                        false,
                        errorMessage).ConfigureAwait(false);

                    throw new InvalidOperationException(errorMessage);
                }

                // Reconstruct the solution by backtracking
                var result = new Dictionary<int, int>();
                int remaining = amount;

                while (remaining > 0)
                {
                    int coin = coinUsed[remaining];

                    if (!result.ContainsKey(coin))
                        result[coin] = 0;

                    result[coin]++;
                    remaining -= coin;
                }

                // Order result by denomination descending for readability
                var orderedResult = result
                    .OrderByDescending(x => x.Key)
                    .ToDictionary(x => x.Key, x => x.Value);

                var totalCoins = orderedResult.Values.Sum();

                _logger.LogInformation(
                    "Successfully calculated {TotalCoins} coins. CorrelationId={CorrelationId}, Result={Result}",
                    totalCoins,
                    correlationId ?? Guid.NewGuid(),
                    JsonSerializer.Serialize(orderedResult));

                // Save successful transaction
                await SaveTransactionAsync(
                    amount,
                    denominations,
                    orderedResult,
                    correlationId,
                    true,
                    null).ConfigureAwait(false);

                return orderedResult;
            }
            catch (ArgumentException ex)
            {
                // Validation errors
                _logger.LogWarning(ex,
                    "Validation error. CorrelationId={CorrelationId}",
                    correlationId ?? Guid.NewGuid());

                await SaveTransactionAsync(
                     amount,
                     denominations,
                     null,
                     correlationId,
                     false,
                     ex.Message).ConfigureAwait(false);

                throw;
            }
            catch (InvalidOperationException)
            {
                // Cannot make exact change - already logged and saved
                throw;
            }
            catch (Exception ex)
            {
                // Unexpected errors
                _logger.LogError(ex,
                    "Unexpected error. CorrelationId={CorrelationId}",
                    correlationId ?? Guid.NewGuid());

                await SaveTransactionAsync(
                     amount,
                     denominations,
                     null,
                     correlationId,
                     false,
                     $"Unexpected error: {ex.Message}").ConfigureAwait(false);

                throw;
            }
        }

        /// <summary>
        /// Throws ArgumentException if inputs are invalid (e.g. null/empty denominations, non-positive amount, missing denomination 1, negative denominations)
        /// </summary>
        /// <param name="denominations"></param>
        /// <param name="amount"></param>
        /// <exception cref="ArgumentException"></exception>
        private void ValidateInputs(int[] denominations, int amount)
        {
            if (denominations == null || denominations.Length == 0)
            {
                throw new ArgumentException(
                    "Denominations cannot be null or empty",
                    nameof(denominations));
            }

            if (amount <= 0)
            {
                throw new ArgumentException(
                    "Amount must be positive",
                    nameof(amount));
            }

            if (!denominations.Contains(1))
            {
                throw new ArgumentException(
                    "Denominations must include value 1 to ensure all amounts can be made",
                    nameof(denominations));
            }

            foreach (var denom in denominations)
            {
                if (denom <= 0)
                {
                    throw new ArgumentException(
                        $"All denominations must be positive. Found: {denom}",
                        nameof(denominations));
                }
            }
        }

        /// <summary>
        /// Save transaction to database asynchronously
        /// </summary>
        private async Task SaveTransactionAsync(
             int originalAmount,
             int[] denominations,
             Dictionary<int, int>? result,
             Guid? correlationId,
             bool success,
             string? errorMessage)
        {
            try
            {
                // Serialize the denominations and result to JSON
                string denominationsJson = JsonSerializer.Serialize(denominations);
                string resultJson = result != null
                    ? JsonSerializer.Serialize(result)
                    : string.Empty;

                // Calculate total coins if successful
                int? totalCoins = result?.Values.Sum();

                // Create a new transaction record
                var transaction = new Transactions
                {
                    Timestamp = DateTime.UtcNow,
                    Denominations = denominationsJson,
                    Amount = originalAmount,
                    Result = resultJson,
                    Success = success,
                    TotalCoins = totalCoins,
                    ErrorMessage = errorMessage,
                    CorrelationId = correlationId ?? Guid.NewGuid()
                };

                // Add and save the transaction
                await _dbContext.Transactions.AddAsync(transaction);
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation(
                    "Transaction saved. TransactionId={TransactionId}, CorrelationId={CorrelationId}, Success={Success}",
                    transaction.TransactionId,
                    transaction.CorrelationId,
                    transaction.Success);
            }
            catch (Exception ex)
            {
                // Log error but don't throw - we don't want DB issues to break the calculation
                _logger.LogError(ex,
                    "Failed to save transaction. CorrelationId={CorrelationId}, Amount={Amount}",
                    correlationId ?? Guid.NewGuid(),
                    originalAmount);
            }
        }
    }
}

