using CoinDispenser_BusinessLayer.Services;
using CoinDispenser_InfrastructureLayer.DbContext;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using FakeItEasy;
using Moq;
namespace CoinDispenser_Test.CoinDispenserServiceTests
{
    [TestClass]
    public class CoinDispenserServiceTests
    {
        private ILogger<CoinDispenserService> _fakeLogger = null!;
        private CoinDispenserDbContext _dbContext = null!;
        private CoinDispenserService _service = null!;

        /// <summary>
        /// Initialize test dependencies before each test
        /// Uses in-memory database for isolation
        /// </summary>
        [TestInitialize]
        public void Setup()
        {
            // Setup in-memory database with unique name for test isolation
            var options = new DbContextOptionsBuilder<CoinDispenserDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            _dbContext = new CoinDispenserDbContext(options);

            // Create fake logger using FakeItEasy
            _fakeLogger = A.Fake<ILogger<CoinDispenserService>>();

            // Create service instance
            _service = new CoinDispenserService(_dbContext, _fakeLogger);
        }

        /// <summary>
        /// Cleanup after each test
        /// </summary>
        [TestCleanup]
        public void Cleanup()
        {
            _dbContext?.Dispose();
        }

        #region Algorithm Correctness Tests

        /// <summary>
        /// Test with standard US coin denominations
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_WithUSCoins_ReturnsOptimalChange()
        {
            // Arrange
            var denominations = new[] { 1, 5, 10, 25 };
            var amount = 63;

            // Act
            var result = await _service.CalculateMinimumCoins(denominations, amount);

            // Assert
            Assert.IsNotNull(result);
            Assert.AreEqual(6, result.Values.Sum()); // 25+25+10+1+1+1 = 6 coins minimum
            Assert.IsTrue(result.ContainsKey(25));
            Assert.AreEqual(2, result[25]); // Two quarters

            // Verify total value equals original amount
            var totalValue = result.Sum(kvp => kvp.Key * kvp.Value);
            Assert.AreEqual(amount, totalValue);
        }

        /// <summary>
        /// Critical test: Proves Dynamic Programming superiority over Greedy algorithm
        /// This is THE KEY TEST that validates the core requirement
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_DynamicProgramming_BeatsGreedyAlgorithm()
        {
            // Arrange
            var denominations = new[] { 1, 3, 4 };
            var amount = 6;

            // Act
            var result = await _service.CalculateMinimumCoins(denominations, amount);

            // Assert - This is CRITICAL for assessment compliance
            Assert.AreEqual(2, result.Values.Sum(), "DP should return 2 coins (optimal), not 3 (greedy)");
            Assert.IsTrue(result.ContainsKey(3), "Should use denomination 3");
            Assert.AreEqual(2, result[3], "Should use exactly 2 coins of value 3");

            // Ensure it's NOT the greedy solution
            Assert.IsFalse(result.ContainsKey(4), "DP solution should not use coin 4 for amount 6");
        }

        /// <summary>
        /// Test multiple scenarios with data-driven approach
        /// </summary>
        [TestMethod]
        [DataRow(new[] { 1, 5, 10, 25 }, 30, 2, DisplayName = "US Coins: 30 cents")]
        [DataRow(new[] { 1, 5, 10, 25 }, 41, 4, DisplayName = "US Coins: 41 cents")]
        [DataRow(new[] { 1, 2, 5 }, 11, 3, DisplayName = "Small denominations: 11")]
        [DataRow(new[] { 1, 5, 10 }, 30, 3, DisplayName = "No quarters: 30")]
        [DataRow(new[] { 1 }, 5, 5, DisplayName = "Single denomination")]
        [DataRow(new[] { 1, 2, 5, 10, 20, 50 }, 87, 5, DisplayName = "Euro cents: 87")]
        public async Task CalculateMinimumCoins_VariousInputs_ReturnsCorrectCoinCount(
            int[] denominations, int amount, int expectedCoinCount)
        {
            // Act
            var result = await _service.CalculateMinimumCoins(denominations, amount);

            // Assert
            Assert.AreEqual(expectedCoinCount, result.Values.Sum());

            // Verify total value
            var totalValue = result.Sum(kvp => kvp.Key * kvp.Value);
            Assert.AreEqual(amount, totalValue);
        }

        /// <summary>
        /// Verify results are ordered by denomination in descending order
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_Results_AreOrderedDescending()
        {
            // Arrange
            var denominations = new[] { 1, 5, 10, 25 };
            var amount = 41;

            // Act
            var result = await _service.CalculateMinimumCoins(denominations, amount);

            // Assert - Results should be ordered largest denomination first
            var keys = result.Keys.ToList();
            for (int i = 0; i < keys.Count - 1; i++)
            {
                Assert.IsTrue(keys[i] > keys[i + 1],
                    $"Results should be ordered descending. Found {keys[i]} before {keys[i + 1]}");
            }
        }

        /// <summary>
        /// Verify total value of coins equals the requested amount
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_TotalValue_EqualsOriginalAmount()
        {
            // Arrange
            var denominations = new[] { 1, 5, 10, 25 };
            var amount = 87;

            // Act
            var result = await _service.CalculateMinimumCoins(denominations, amount);

            // Assert
            var totalValue = result.Sum(kvp => kvp.Key * kvp.Value);
            Assert.AreEqual(amount, totalValue, "Total coin value must equal requested amount");
        }

        #endregion

        #region Validation Tests

        /// <summary>
        /// Test validation: null denominations should throw
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_NullDenominations_ThrowsArgumentException()
        {
            // Arrange
            int[] denominations = null!;
            var amount = 50;

            // Act & Assert
            var exception = await Assert.ThrowsExceptionAsync<ArgumentNullException>(
                async () => await _service.CalculateMinimumCoins(denominations, amount));

            Assert.IsFalse(exception.Message.Contains("cannot be null or empty"));
       
        }

        /// <summary>
        /// Test validation: empty denominations should throw
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_EmptyDenominations_ThrowsArgumentException()
        {
            // Arrange
            var denominations = Array.Empty<int>();
            var amount = 50;

            // Act & Assert
            var exception = await Assert.ThrowsExceptionAsync<ArgumentException>(
                async () => await _service.CalculateMinimumCoins(denominations, amount));

            Assert.IsTrue(exception.Message.Contains("cannot be null or empty"));
        }

        /// <summary>
        /// Test validation: negative amount should throw
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_NegativeAmount_ThrowsArgumentException()
        {
            // Arrange
            var denominations = new[] { 1, 5, 10 };
            var amount = -5;

            // Act & Assert
            var exception = await Assert.ThrowsExceptionAsync<ArgumentException>(
                async () => await _service.CalculateMinimumCoins(denominations, amount));

            Assert.IsTrue(exception.Message.Contains("must be positive"));
            Assert.AreEqual("amount", exception.ParamName);
        }

        /// <summary>
        /// Test validation: zero amount should throw
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_ZeroAmount_ThrowsArgumentException()
        {
            // Arrange
            var denominations = new[] { 1, 5, 10 };
            var amount = 0;

            // Act & Assert
            var exception = await Assert.ThrowsExceptionAsync<ArgumentException>(
                async () => await _service.CalculateMinimumCoins(denominations, amount));

            Assert.IsTrue(exception.Message.Contains("must be positive"));
        }

        /// <summary>
        /// Test validation: denominations must include 1 (per assessment requirement)
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_MissingDenomination1_ThrowsArgumentException()
        {
            // Arrange - Missing denomination 1 (requirement: V1 = 1)
            var denominations = new[] { 5, 10, 25 };
            var amount = 50;

            // Act & Assert
            var exception = await Assert.ThrowsExceptionAsync<ArgumentException>(
                async () => await _service.CalculateMinimumCoins(denominations, amount));

            Assert.IsTrue(exception.Message.Contains("must include value 1"),
                "Assessment requires V1 = 1 to ensure all amounts can be made");
        }

        /// <summary>
        /// Test validation: negative denomination should throw
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_NegativeDenomination_ThrowsArgumentException()
        {
            // Arrange
            var denominations = new[] { 1, 5, -10, 25 };
            var amount = 50;

            // Act & Assert
            var exception = await Assert.ThrowsExceptionAsync<ArgumentException>(
                async () => await _service.CalculateMinimumCoins(denominations, amount));

            Assert.IsTrue(exception.Message.Contains("must be positive"));
        }

        /// <summary>
        /// Test validation: zero denomination should throw
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_ZeroDenomination_ThrowsArgumentException()
        {
            // Arrange
            var denominations = new[] { 0, 1, 5, 10 };
            var amount = 50;

            // Act & Assert
            var exception = await Assert.ThrowsExceptionAsync<ArgumentException>(
                async () => await _service.CalculateMinimumCoins(denominations, amount));

            Assert.IsTrue(exception.Message.Contains("must be positive"));
        }

        #endregion

        #region Database Transaction Logging Tests

        /// <summary>
        /// Test that successful calculations are saved to database with all fields
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_Success_SavesTransactionWithAllFields()
        {
            // Arrange
            var denominations = new[] { 1, 5, 10, 25 };
            var amount = 63;
            var correlationId = Guid.NewGuid();

            // Act
            var result = await _service.CalculateMinimumCoins(denominations, amount, correlationId);

            // Wait for async database save to complete
            await Task.Delay(500);

            // Assert - Verify transaction was saved
            var transaction = await _dbContext.Transactions
                .FirstOrDefaultAsync(t => t.CorrelationId == correlationId);

            Assert.IsNotNull(transaction, "Transaction should be saved to database");
            Assert.AreEqual(amount, transaction.Amount);
            Assert.IsTrue(transaction.Success, "Transaction should be marked as successful");
            Assert.IsNotNull(transaction.TotalCoins);
            Assert.AreEqual(6, transaction.TotalCoins.Value, "Should record 6 total coins");
            Assert.IsNull(transaction.ErrorMessage, "Successful transaction should have no error message");
            Assert.AreEqual(correlationId, transaction.CorrelationId);
            Assert.IsTrue(transaction.Timestamp <= DateTime.UtcNow);
            Assert.IsTrue(transaction.Timestamp >= DateTime.UtcNow.AddMinutes(-1));

            // Verify serialized denominations
            var savedDenominations = JsonSerializer.Deserialize<int[]>(transaction.Denominations);
            CollectionAssert.AreEqual(denominations, savedDenominations);

            // Verify serialized result
            var savedResult = JsonSerializer.Deserialize<Dictionary<int, int>>(transaction.Result);
            Assert.AreEqual(result.Count, savedResult!.Count);
            foreach (var kvp in result)
            {
                Assert.AreEqual(kvp.Value, savedResult[kvp.Key]);
            }
        }

        /// <summary>
        /// Test that validation failures are logged to database
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_ValidationError_SavesFailedTransactionWithError()
        {
            // Arrange
            var denominations = new[] { 5, 10, 25 }; // Missing 1
            var amount = 50;
            var correlationId = Guid.NewGuid();

            // Act & Assert
            await Assert.ThrowsExceptionAsync<ArgumentException>(
                async () => await _service.CalculateMinimumCoins(denominations, amount, correlationId));

            // Wait for async save
            await Task.Delay(500);

            // Verify failed transaction was logged
            var transaction = await _dbContext.Transactions
                .FirstOrDefaultAsync(t => t.CorrelationId == correlationId);

            Assert.IsNotNull(transaction, "Failed transaction should be logged");
            Assert.IsFalse(transaction.Success, "Transaction should be marked as failed");
            Assert.IsNotNull(transaction.ErrorMessage);
            Assert.IsTrue(transaction.ErrorMessage.Contains("must include value 1"));
            Assert.IsNull(transaction.TotalCoins, "Failed transaction should not have coin count");
        }

        /// <summary>
        /// Test that correlation ID is auto-generated if not provided
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_NoCorrelationId_GeneratesOne()
        {
            // Arrange
            var denominations = new[] { 1, 5, 10 };
            var amount = 30;

            // Act - No correlation ID provided
            var result = await _service.CalculateMinimumCoins(denominations, amount);
            await Task.Delay(500);

            // Assert - Service should generate correlation ID
            var transaction = await _dbContext.Transactions
                .OrderByDescending(t => t.TransactionId)
                .FirstOrDefaultAsync();

            Assert.IsNotNull(transaction);
            Assert.IsNotNull(transaction.CorrelationId);
            Assert.AreNotEqual(Guid.Empty, transaction.CorrelationId);
        }

        /// <summary>
        /// Test that multiple transactions are saved independently
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_MultipleTransactions_AllSavedIndependently()
        {
            // Arrange
            var scenarios = new[]
            {
                (new[] { 1, 5, 10 }, 30, Guid.NewGuid()),
                (new[] { 1, 5, 10, 25 }, 63, Guid.NewGuid()),
                (new[] { 1, 2, 5 }, 11, Guid.NewGuid())
            };

            // Act
            foreach (var (denoms, amt, corrId) in scenarios)
            {
                await _service.CalculateMinimumCoins(denoms, amt, corrId);
            }

            await Task.Delay(1000);

            // Assert
            var transactions = await _dbContext.Transactions.ToListAsync();
            Assert.AreEqual(3, transactions.Count, "All transactions should be saved");

            foreach (var (_, _, corrId) in scenarios)
            {
                Assert.IsTrue(transactions.Any(t => t.CorrelationId == corrId),
                    $"Transaction with correlation ID {corrId} should exist");
            }
        }

        #endregion

        #region Edge Cases and Boundary Tests

        /// <summary>
        /// Test minimum amount: 1
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_Amount1_ReturnsSingleCoin()
        {
            // Arrange
            var denominations = new[] { 1, 5, 10, 25 };
            var amount = 1;

            // Act
            var result = await _service.CalculateMinimumCoins(denominations, amount);

            // Assert
            Assert.AreEqual(1, result.Count, "Should have only one denomination");
            Assert.AreEqual(1, result.Values.Sum(), "Should be exactly 1 coin");
            Assert.IsTrue(result.ContainsKey(1));
            Assert.AreEqual(1, result[1]);
        }

        /// <summary>
        /// Test with only one denomination (edge case)
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_SingleDenomination_Works()
        {
            // Arrange
            var denominations = new[] { 1 };
            var amount = 10;

            // Act
            var result = await _service.CalculateMinimumCoins(denominations, amount);

            // Assert
            Assert.AreEqual(1, result.Count);
            Assert.AreEqual(10, result[1]);
        }

        /// <summary>
        /// Test with large amount to verify performance
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_LargeAmount_CalculatesEfficiently()
        {
            // Arrange
            var denominations = new[] { 1, 5, 10, 25, 100 };
            var amount = 9999;

            // Act
            var startTime = DateTime.UtcNow;
            var result = await _service.CalculateMinimumCoins(denominations, amount);
            var duration = DateTime.UtcNow - startTime;

            // Assert
            Assert.IsNotNull(result);
            Assert.IsTrue(duration.TotalMilliseconds < 2000,
                $"Calculation should complete quickly. Took: {duration.TotalMilliseconds}ms");

            var totalValue = result.Sum(kvp => kvp.Key * kvp.Value);
            Assert.AreEqual(amount, totalValue);
        }

        /// <summary>
        /// Test international currency denominations
        /// </summary>
        [TestMethod]
        [DataRow(new[] { 1, 2, 5, 10, 20, 50, 100 }, 163, DisplayName = "Euro cents")]
        [DataRow(new[] { 1, 5, 10, 50, 100, 500 }, 678, DisplayName = "Japanese Yen")]
        [DataRow(new[] { 1, 2, 5, 10, 20, 50, 100, 200 }, 387, DisplayName = "British Pence")]
        public async Task CalculateMinimumCoins_InternationalCurrencies_Works(int[] denominations, int amount)
        {
            // Act
            var result = await _service.CalculateMinimumCoins(denominations, amount);

            // Assert
            var totalValue = result.Sum(kvp => kvp.Key * kvp.Value);
            Assert.AreEqual(amount, totalValue);
            Assert.IsTrue(result.Values.Sum() > 0);
        }

        /// <summary>
        /// Test that duplicates in denominations are handled correctly
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_DuplicateDenominations_HandlesCorrectly()
        {
            // Arrange
            var denominations = new[] { 1, 5, 5, 10, 25 }; // Duplicate 5
            var amount = 30;

            // Act
            var result = await _service.CalculateMinimumCoins(denominations, amount);

            // Assert
            Assert.IsNotNull(result);
            var totalValue = result.Sum(kvp => kvp.Key * kvp.Value);
            Assert.AreEqual(amount, totalValue);
        }

        #endregion

        #region Performance and Concurrency Tests

        /// <summary>
        /// Test performance with very large amount
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_Performance_CompletesQuickly()
        {
            // Arrange
            var denominations = new[] { 1, 5, 10, 25, 50, 100 };
            var amount = 99999;

            // Act
            var startTime = DateTime.UtcNow;
            var result = await _service.CalculateMinimumCoins(denominations, amount);
            var duration = DateTime.UtcNow - startTime;

            // Assert
            Assert.IsTrue(duration.TotalSeconds < 5,
                $"Algorithm should complete in under 5 seconds for large amounts. Took: {duration.TotalSeconds}s");

            var totalValue = result.Sum(kvp => kvp.Key * kvp.Value);
            Assert.AreEqual(amount, totalValue);
        }

        /// <summary>
        /// Test multiple sequential calls
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_MultipleSequentialCalls_AllSucceed()
        {
            // Arrange
            var denominations = new[] { 1, 5, 10, 25 };
            var amounts = new[] { 10, 25, 50, 75, 100 };

            // Act & Assert
            foreach (var amount in amounts)
            {
                var result = await _service.CalculateMinimumCoins(denominations, amount);
                Assert.IsNotNull(result);
                Assert.IsTrue(result.Values.Sum() > 0);

                var totalValue = result.Sum(kvp => kvp.Key * kvp.Value);
                Assert.AreEqual(amount, totalValue);
            }
        }

        /// <summary>
        /// Test concurrent calls (async safety)
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_ConcurrentCalls_AllSucceed()
        {
            // Arrange
            var denominations = new[] { 1, 5, 10, 25 };
            var amounts = new[] { 10, 25, 50, 75, 100, 125, 150 };

            // Act - Execute concurrently
            var tasks = amounts.Select(amount =>
                _service.CalculateMinimumCoins(denominations, amount, Guid.NewGuid()));

            var results = await Task.WhenAll(tasks);

            // Assert
            Assert.AreEqual(amounts.Length, results.Length);
            foreach (var result in results)
            {
                Assert.IsNotNull(result);
                Assert.IsTrue(result.Values.Sum() > 0);
            }
        }

        #endregion

        #region Additional Algorithm Test Cases

        /// <summary>
        /// Test another greedy-failing scenario
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_AnotherGreedyFailCase_ReturnsOptimal()
        {
            // Arrange
            
            var denominations = new[] { 1, 5, 6, 9 };
            var amount = 11;

            // Act
            var result = await _service.CalculateMinimumCoins(denominations, amount);

            // Assert
            Assert.AreEqual(2, result.Values.Sum(), "Should use DP optimal solution");
            Assert.IsTrue(result.ContainsKey(5));
            Assert.IsTrue(result.ContainsKey(6));
        }

        /// <summary>
        /// Test exact denomination match
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_ExactDenominationMatch_ReturnsSingleCoin()
        {
            // Arrange
            var denominations = new[] { 1, 5, 10, 25 };
            var amount = 25;

            // Act
            var result = await _service.CalculateMinimumCoins(denominations, amount);

            // Assert
            Assert.AreEqual(1, result.Values.Sum());
            Assert.IsTrue(result.ContainsKey(25));
            Assert.AreEqual(1, result[25]);
        }

        /// <summary>
        /// Test all same denomination usage
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_AllSameDenomination_Works()
        {
            // Arrange
            var denominations = new[] { 1, 5, 10, 25 };
            var amount = 50; // 2 × 25

            // Act
            var result = await _service.CalculateMinimumCoins(denominations, amount);

            // Assert
            Assert.AreEqual(2, result.Values.Sum());
            Assert.IsTrue(result.ContainsKey(25));
            Assert.AreEqual(2, result[25]);
        }

        #endregion
    }
}
