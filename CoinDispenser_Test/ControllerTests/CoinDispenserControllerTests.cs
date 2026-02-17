using CoinDispenser_ApiLayer.Controllers;
using CoinDispenser_ApiLayer.Model;
using CoinDispenser_BusinessLayer.Interfaces;
using FakeItEasy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CoinDispenser_Test.ControllerTests
{
    [TestClass]
    public class CoinDispenserControllerTests
    {
        private ICoinDispenserService _fakeCoinService = null!;
        private ILogger<CoinDispenserController> _fakeLogger = null!;
        private CoinDispenserController _controller = null!;

        [TestInitialize]
        public void Setup()
        {
            _fakeCoinService = A.Fake<ICoinDispenserService>();
            _fakeLogger = A.Fake<ILogger<CoinDispenserController>>();
            _controller = new CoinDispenserController(_fakeCoinService, _fakeLogger);
        }

        #region Happy Path Tests

        /// <summary>
        /// Test successful calculation returns 200 OK with correct response
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_ValidRequest_Returns200OkWithCorrectResponse()
        {
            // Arrange
            var request = new CoinRequest
            {
                Denominations = new[] { 1, 5, 10, 25 },
                Amount = 63
            };

            var expectedResult = new Dictionary<int, int>
            {
                { 25, 2 },
                { 10, 1 },
                { 1, 3 }
            };

            A.CallTo(() => _fakeCoinService.CalculateMinimumCoins(
                A<int[]>._,
                A<int>._,
                A<Guid?>._))
                .Returns(Task.FromResult(expectedResult));

            // Act
            var result = await _controller.CalculateMinimumCoins(request);

            // Assert
            Assert.IsInstanceOfType(result, typeof(OkObjectResult));
            var okResult = result as OkObjectResult;
            Assert.IsNotNull(okResult);
            Assert.AreEqual(StatusCodes.Status200OK, okResult.StatusCode);

            var response = okResult.Value as CoinResponse;
            Assert.IsNotNull(response);
            Assert.IsTrue(response.Success);
            Assert.AreEqual(6, response.TotalCoins);
            Assert.AreEqual(63, response.OriginalAmount);
            Assert.IsNotNull(response.CoinCombination);
            Assert.AreEqual(3, response.CoinCombination.Count);

            // Verify service was called with correct parameters
            A.CallTo(() => _fakeCoinService.CalculateMinimumCoins(
                A<int[]>.That.IsSameSequenceAs(request.Denominations),
                request.Amount,
                A<Guid?>._))
                .MustHaveHappenedOnceExactly();
        }

        /// <summary>
        /// Test response includes correlation ID
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_Success_IncludesCorrelationId()
        {
            // Arrange
            var request = new CoinRequest
            {
                Denominations = new[] { 1, 5, 10 },
                Amount = 30
            };

            A.CallTo(() => _fakeCoinService.CalculateMinimumCoins(A<int[]>._, A<int>._, A<Guid?>._))
                .Returns(Task.FromResult(new Dictionary<int, int> { { 10, 3 } }));

            // Act
            var result = await _controller.CalculateMinimumCoins(request);

            // Assert
            var okResult = result as OkObjectResult;
            var response = okResult?.Value as CoinResponse;
            Assert.IsNotNull(response);
            Assert.AreNotEqual(Guid.Empty, response.CorrelationId);
        }

        #endregion

        #region Validation Tests

        /// <summary>
        /// Test null request returns 400 Bad Request
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_NullRequest_Returns400BadRequest()
        {
            // Act
            var result = await _controller.CalculateMinimumCoins(null!);

            // Assert
            Assert.IsInstanceOfType(result, typeof(BadRequestObjectResult));
            var badRequest = result as BadRequestObjectResult;
            Assert.AreEqual(StatusCodes.Status400BadRequest, badRequest!.StatusCode);

            var errorResponse = badRequest.Value as ErrorResponse;
            Assert.IsNotNull(errorResponse);
            Assert.IsTrue(errorResponse.Error.Contains("Validation failed"));
        }

        /// <summary>
        /// Test null denominations returns 400
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_NullDenominations_Returns400BadRequest()
        {
            // Arrange
            var request = new CoinRequest
            {
                Denominations = null!,
                Amount = 50
            };

            // Act
            var result = await _controller.CalculateMinimumCoins(request);

            // Assert
            Assert.IsInstanceOfType(result, typeof(BadRequestObjectResult));
            var badRequest = result as BadRequestObjectResult;
            var errorResponse = badRequest!.Value as ErrorResponse;
            Assert.IsNotNull(errorResponse);
            Assert.IsTrue(errorResponse.Details!.Any(e => e.Contains("cannot be null or empty")));
        }

        /// <summary>
        /// Test empty denominations returns 400
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_EmptyDenominations_Returns400BadRequest()
        {
            // Arrange
            var request = new CoinRequest
            {
                Denominations = Array.Empty<int>(),
                Amount = 50
            };

            // Act
            var result = await _controller.CalculateMinimumCoins(request);

            // Assert
            Assert.IsInstanceOfType(result, typeof(BadRequestObjectResult));
        }

        /// <summary>
        /// Test missing denomination 1 returns 400
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_MissingDenomination1_Returns400BadRequest()
        {
            // Arrange
            var request = new CoinRequest
            {
                Denominations = new[] { 5, 10, 25 },
                Amount = 50
            };

            // Act
            var result = await _controller.CalculateMinimumCoins(request);

            // Assert
            Assert.IsInstanceOfType(result, typeof(BadRequestObjectResult));
            var badRequest = result as BadRequestObjectResult;
            var errorResponse = badRequest!.Value as ErrorResponse;
            Assert.IsTrue(errorResponse!.Details!.Any(e => e.Contains("must include value 1")));
        }

        /// <summary>
        /// Test negative amount returns 400
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_NegativeAmount_Returns400BadRequest()
        {
            // Arrange
            var request = new CoinRequest
            {
                Denominations = new[] { 1, 5, 10 },
                Amount = -10
            };

            // Act
            var result = await _controller.CalculateMinimumCoins(request);

            // Assert
            Assert.IsInstanceOfType(result, typeof(BadRequestObjectResult));
            var badRequest = result as BadRequestObjectResult;
            var errorResponse = badRequest!.Value as ErrorResponse;
            Assert.IsTrue(errorResponse!.Details!.Any(e => e.Contains("must be a positive number")));
        }

        /// <summary>
        /// Test zero amount returns 400
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_ZeroAmount_Returns400BadRequest()
        {
            // Arrange
            var request = new CoinRequest
            {
                Denominations = new[] { 1, 5, 10 },
                Amount = 0
            };

            // Act
            var result = await _controller.CalculateMinimumCoins(request);

            // Assert
            Assert.IsInstanceOfType(result, typeof(BadRequestObjectResult));
        }

        /// <summary>
        /// Test negative denomination returns 400
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_NegativeDenomination_Returns400BadRequest()
        {
            // Arrange
            var request = new CoinRequest
            {
                Denominations = new[] { 1, 5, -10, 25 },
                Amount = 50
            };

            // Act
            var result = await _controller.CalculateMinimumCoins(request);

            // Assert
            Assert.IsInstanceOfType(result, typeof(BadRequestObjectResult));
            var badRequest = result as BadRequestObjectResult;
            var errorResponse = badRequest!.Value as ErrorResponse;
            Assert.IsTrue(errorResponse!.Details!.Any(e => e.Contains("must be positive")));
        }

        /// <summary>
        /// Test too many denominations (DoS protection)
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_TooManyDenominations_Returns400BadRequest()
        {
            // Arrange
            var request = new CoinRequest
            {
                Denominations = Enumerable.Range(1, 101).ToArray(), // More than MAX_DENOMINATIONS (100)
                Amount = 50
            };

            // Act
            var result = await _controller.CalculateMinimumCoins(request);

            // Assert
            Assert.IsInstanceOfType(result, typeof(BadRequestObjectResult));
            var badRequest = result as BadRequestObjectResult;
            var errorResponse = badRequest!.Value as ErrorResponse;
            Assert.IsTrue(errorResponse!.Details!.Any(e => e.Contains("Maximum 100 denominations")));
        }

        /// <summary>
        /// Test amount exceeding maximum
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_AmountTooLarge_Returns400BadRequest()
        {
            // Arrange
            var request = new CoinRequest
            {
                Denominations = new[] { 1, 5, 10 },
                Amount = 1_000_001 // More than MAX_AMOUNT (1,000,000)
            };

            // Act
            var result = await _controller.CalculateMinimumCoins(request);

            // Assert
            Assert.IsInstanceOfType(result, typeof(BadRequestObjectResult));
            var badRequest = result as BadRequestObjectResult;
            var errorResponse = badRequest!.Value as ErrorResponse;
            Assert.IsTrue(errorResponse!.Details!.Any(e => e.Contains("cannot exceed")));
        }

        /// <summary>
        /// Test duplicate denominations are rejected
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_DuplicateDenominations_Returns400BadRequest()
        {
            // Arrange
            var request = new CoinRequest
            {
                Denominations = new[] { 1, 5, 5, 10 }, // Duplicate 5
                Amount = 30
            };

            // Act
            var result = await _controller.CalculateMinimumCoins(request);

            // Assert
            Assert.IsInstanceOfType(result, typeof(BadRequestObjectResult));
            var badRequest = result as BadRequestObjectResult;
            var errorResponse = badRequest!.Value as ErrorResponse;
            Assert.IsTrue(errorResponse!.Details!.Any(e => e.Contains("Duplicate denominations")));
        }

        /// <summary>
        /// Test denomination exceeding maximum value
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_DenominationTooLarge_Returns400BadRequest()
        {
            // Arrange
            var request = new CoinRequest
            {
                Denominations = new[] { 1, 5, 10, 10_001 }, // Exceeds MAX_DENOMINATION_VALUE (10,000)
                Amount = 50
            };

            // Act
            var result = await _controller.CalculateMinimumCoins(request);

            // Assert
            Assert.IsInstanceOfType(result, typeof(BadRequestObjectResult));
            var badRequest = result as BadRequestObjectResult;
            var errorResponse = badRequest!.Value as ErrorResponse;
            Assert.IsTrue(errorResponse!.Details!.Any(e => e.Contains("cannot exceed 10000")));
        }

        #endregion

        #region Error Handling Tests

        /// <summary>
        /// Test ArgumentException from service returns 400
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_ServiceThrowsArgumentException_Returns400BadRequest()
        {
            // Arrange
            var request = new CoinRequest
            {
                Denominations = new[] { 1, 5, 10 },
                Amount = 30
            };

            A.CallTo(() => _fakeCoinService.CalculateMinimumCoins(A<int[]>._, A<int>._, A<Guid?>._))
                .Throws(new ArgumentException("Invalid input from service"));

            // Act
            var result = await _controller.CalculateMinimumCoins(request);

            // Assert
            Assert.IsInstanceOfType(result, typeof(BadRequestObjectResult));
            var badRequest = result as BadRequestObjectResult;
            var errorResponse = badRequest!.Value as ErrorResponse;
            Assert.IsTrue(errorResponse!.Error!.Contains("Invalid input from service"));
        }

        /// <summary>
        /// Test InvalidOperationException from service returns 400
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_ServiceThrowsInvalidOperationException_Returns400BadRequest()
        {
            // Arrange
            var request = new CoinRequest
            {
                Denominations = new[] { 1, 5, 10 },
                Amount = 30
            };

            A.CallTo(() => _fakeCoinService.CalculateMinimumCoins(A<int[]>._, A<int>._, A<Guid?>._))
                .Throws(new InvalidOperationException("Cannot make exact change"));

            // Act
            var result = await _controller.CalculateMinimumCoins(request);

            // Assert
            Assert.IsInstanceOfType(result, typeof(BadRequestObjectResult));
            var badRequest = result as BadRequestObjectResult;
            var errorResponse = badRequest!.Value as ErrorResponse;
            Assert.IsTrue(errorResponse!.Error!.Contains("Cannot make exact change"));
        }

        /// <summary>
        /// Test unexpected exception returns 500 Internal Server Error
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_ServiceThrowsUnexpectedException_Returns500InternalServerError()
        {
            // Arrange
            var request = new CoinRequest
            {
                Denominations = new[] { 1, 5, 10 },
                Amount = 30
            };

            A.CallTo(() => _fakeCoinService.CalculateMinimumCoins(A<int[]>._, A<int>._, A<Guid?>._))
                .Throws(new Exception("Database connection failed"));

            // Act
            var result = await _controller.CalculateMinimumCoins(request);

            // Assert
            Assert.IsInstanceOfType(result, typeof(ObjectResult));
            var objectResult = result as ObjectResult;
            Assert.AreEqual(StatusCodes.Status500InternalServerError, objectResult!.StatusCode!);

            var errorResponse = objectResult.Value as ErrorResponse;
            Assert.IsNotNull(errorResponse);
            Assert.IsTrue(errorResponse.Error.Contains("unexpected error occurred"));
        }

        #endregion

        #region Health Check Tests

        /// <summary>
        /// Test health check endpoint returns 200 OK
        /// </summary>
        [TestMethod]
        public void HealthCheck_ReturnsOkWithHealthStatus()
        {
            // Act
            var result = _controller.HealthCheck();

            // Assert
            Assert.IsInstanceOfType(result, typeof(OkObjectResult));
            var okResult = result as OkObjectResult;
            Assert.AreEqual(StatusCodes.Status200OK, okResult!.StatusCode!);
            Assert.IsNotNull(okResult.Value);
        }

        #endregion

        #region Integration Verification Tests

        /// <summary>
        /// Test that controller passes correlation ID to service
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_PassesCorrelationIdToService()
        {
            // Arrange
            var request = new CoinRequest
            {
                Denominations = new[] { 1, 5, 10 },
                Amount = 30
            };

            Guid? capturedCorrelationId = null;

            A.CallTo(() => _fakeCoinService.CalculateMinimumCoins(
                A<int[]>._,
                A<int>._,
                A<Guid?>._))
                .Invokes((int[] d, int a, Guid? corrId) => capturedCorrelationId = corrId)
                .Returns(Task.FromResult(new Dictionary<int, int> { { 10, 3 } }));

            // Act
            await _controller.CalculateMinimumCoins(request);

            // Assert
            Assert.IsNotNull(capturedCorrelationId);
            Assert.AreNotEqual(Guid.Empty, capturedCorrelationId.Value);
        }

        /// <summary>
        /// Test multiple validation errors are all returned
        /// </summary>
        [TestMethod]
        public async Task CalculateMinimumCoins_MultipleValidationErrors_ReturnsAllErrors()
        {
            // Arrange
            var request = new CoinRequest
            {
                Denominations = new[] { -5, 10 }, // Negative denomination AND missing 1
                Amount = 0 // Invalid amount
            };

            // Act
            var result = await _controller.CalculateMinimumCoins(request);

            // Assert
            var badRequest = result as BadRequestObjectResult;
            var errorResponse = badRequest!.Value! as ErrorResponse;
            Assert.IsTrue(errorResponse!.Details!.Count >= 2, "Should have multiple validation errors");
        }

        #endregion
    }
}
