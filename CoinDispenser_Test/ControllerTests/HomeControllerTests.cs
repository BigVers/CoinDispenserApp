using CoinDispenser_ApiLayer.Model;
using CoinDispenser_PresentationLayer.Controllers;
using CoinDispenser_PresentationLayer.Models;
using FakeItEasy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http.Json;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;

namespace CoinDispenser_Test.ControllerTests
{
    [TestClass]
    public class HomeControllerTests
    {
        private ILogger<HomeController> _fakeLogger = null!;
        private IConfiguration _fakeConfiguration = null!;
        private FakeHttpMessageHandler _fakeHttpMessageHandler = null!;
        private HttpClient _httpClient = null!;
        private HomeController _controller = null!;

        [TestInitialize]
        public void Setup()
        {
            _fakeLogger = A.Fake<ILogger<HomeController>>();
            _fakeConfiguration = A.Fake<IConfiguration>();
            _fakeHttpMessageHandler = new FakeHttpMessageHandler();
            _httpClient = new HttpClient(_fakeHttpMessageHandler);

            // Setup configuration
            A.CallTo(() => _fakeConfiguration["AppSettings:BaseUrl"])
                .Returns("http://localhost:5000/api/coindispenser/calculate");
            A.CallTo(() => _fakeConfiguration["AppSettings:ApiKey"])
                .Returns("test-api-key-12345");

            _controller = new HomeController(_fakeLogger, _httpClient, _fakeConfiguration);

            // Setup ViewData and TempData for controller
            _controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            };
            _controller.TempData = new TempDataDictionary(
                _controller.HttpContext,
                A.Fake<ITempDataProvider>());
        }

        [TestCleanup]
        public void Cleanup()
        {
            _httpClient?.Dispose();
        }

        #region Index Action Tests

        /// <summary>
        /// Test that Index returns the view
        /// </summary>
        [TestMethod]
        public void Index_ReturnsViewResult()
        {
            // Act
            var result = _controller.Index();

            // Assert
            Assert.IsInstanceOfType(result, typeof(ViewResult));
        }

        #endregion

        #region Calculate Action - Happy Path Tests

        /// <summary>
        /// Test successful calculation with valid input
        /// </summary>
        [TestMethod]
        public async Task Calculate_ValidInput_ReturnsViewWithResult()
        {
            // Arrange
            var denominations = "1,5,10,25";
            var amount = 63;

            var apiResponse = new CoinResponse
            {
                Success = true,
                CoinCombination = new Dictionary<int, int>
                {
                    { 25, 2 },
                    { 10, 1 },
                    { 1, 3 }
                },
                TotalCoins = 6,
                OriginalAmount = 63,
                CorrelationId = Guid.NewGuid()
            };

            _fakeHttpMessageHandler.SetupResponse(HttpStatusCode.OK, apiResponse);

            // Act
            var result = await _controller.Calculate(denominations, amount);

            // Assert
            Assert.IsInstanceOfType(result, typeof(ViewResult));
            var viewResult = result as ViewResult;
            Assert.AreEqual("Index", viewResult!.ViewName);

            // Verify ViewBag contains the input data
            Assert.AreEqual(amount, _controller.ViewBag.Amount);
            Assert.AreEqual(denominations, _controller.ViewBag.Denominations);

            // Verify model contains the coin combination
            Assert.IsInstanceOfType(viewResult.Model, typeof(Dictionary<int, int>));
            var model = viewResult.Model as Dictionary<int, int>;
            Assert.AreEqual(3, model!.Count);
        }

        /// <summary>
        /// Test that API key is included in request headers
        /// </summary>
        [TestMethod]
        public async Task Calculate_IncludesApiKeyInRequestHeader()
        {
            // Arrange
            var denominations = "1,5,10";
            var amount = 30;

            var apiResponse = new CoinResponse
            {
                Success = true,
                CoinCombination = new Dictionary<int, int> { { 10, 3 } },
                TotalCoins = 3,
                OriginalAmount = 30,
                CorrelationId = Guid.NewGuid()
            };

            _fakeHttpMessageHandler.SetupResponse(HttpStatusCode.OK, apiResponse);

            // Act
            await _controller.Calculate(denominations, amount);

            // Assert
            var capturedRequest = _fakeHttpMessageHandler.CapturedRequest;
            Assert.IsNotNull(capturedRequest);
            Assert.IsTrue(capturedRequest.Headers.Contains("X-API-Key"));
            var apiKeyValues = capturedRequest.Headers.GetValues("X-API-Key");
            Assert.IsTrue(apiKeyValues.Contains("test-api-key-12345"));
        }

        /// <summary>
        /// Test that request body contains correct data
        /// </summary>
        [TestMethod]
        public async Task Calculate_SendsCorrectRequestBody()
        {
            // Arrange
            var denominations = "1,5,10,25";
            var amount = 63;

            var apiResponse = new CoinResponse
            {
                Success = true,
                CoinCombination = new Dictionary<int, int>(),
                TotalCoins = 0,
                OriginalAmount = 63,
                CorrelationId = Guid.NewGuid()
            };

            _fakeHttpMessageHandler.SetupResponse(HttpStatusCode.OK, apiResponse);

            // Act
            await _controller.Calculate(denominations, amount);

            // Assert
            var capturedRequest = _fakeHttpMessageHandler.CapturedRequest;
            Assert.IsNotNull(capturedRequest!.Content!);

            var requestContent = await capturedRequest.Content.ReadAsStringAsync();
            var coinRequest = JsonSerializer.Deserialize<CoinRequest>(
                requestContent,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            Assert.IsNotNull(coinRequest);
            Assert.AreEqual(amount, coinRequest.Amount);
            CollectionAssert.AreEqual(new[] { 1, 5, 10, 25 }, coinRequest.Denominations);
        }

        #endregion

        #region Calculate Action - Error Handling Tests

        /// <summary>
        /// Test invalid denomination format (non-numeric)
        /// </summary>
        [TestMethod]
        public async Task Calculate_InvalidDenominationFormat_ReturnsViewWithError()
        {
            // Arrange
            var denominations = "1,abc,10"; // Invalid format
            var amount = 30;

            // Act
            var result = await _controller.Calculate(denominations, amount);

            // Assert
            Assert.IsInstanceOfType(result, typeof(ViewResult));
            var viewResult = result as ViewResult;
            Assert.AreEqual("Index", viewResult!.ViewName);
            Assert.IsNotNull(_controller.ViewBag.Error);
            Assert.IsTrue(_controller.ViewBag.Error.ToString().Contains("Invalid input"));
        }

        /// <summary>
        /// Test API returns error response
        /// </summary>
        [TestMethod]
        public async Task Calculate_ApiReturnsError_ReturnsViewWithError()
        {
            // Arrange
            var denominations = "5,10,25"; // Missing 1
            var amount = 30;

            _fakeHttpMessageHandler.SetupResponse(HttpStatusCode.BadRequest, new ErrorResponse
            {
                Error = "Validation failed",
                Details = new List<string> { "Denominations must include value 1" },
                CorrelationId = Guid.NewGuid()
            });

            // Act
            var result = await _controller.Calculate(denominations, amount);

            // Assert
            Assert.IsInstanceOfType(result, typeof(ViewResult));
            Assert.IsNotNull(_controller.ViewBag.Error);
            Assert.IsTrue(_controller.ViewBag.Error.ToString().Contains("error occurred"));
        }

        /// <summary>
        /// Test API returns 401 Unauthorized
        /// </summary>
        [TestMethod]
        public async Task Calculate_ApiReturnsUnauthorized_ReturnsViewWithError()
        {
            // Arrange
            var denominations = "1,5,10";
            var amount = 30;

            _fakeHttpMessageHandler.SetupResponse(HttpStatusCode.Unauthorized, new { error = "Unauthorized" });

            // Act
            var result = await _controller.Calculate(denominations, amount);

            // Assert
            Assert.IsInstanceOfType(result, typeof(ViewResult));
            Assert.IsNotNull(_controller.ViewBag.Error);
        }

        /// <summary>
        /// Test API returns 500 Internal Server Error
        /// </summary>
        [TestMethod]
        public async Task Calculate_ApiReturnsServerError_ReturnsViewWithError()
        {
            // Arrange
            var denominations = "1,5,10";
            var amount = 30;

            _fakeHttpMessageHandler.SetupResponse(HttpStatusCode.InternalServerError, new { error = "Server error" });

            // Act
            var result = await _controller.Calculate(denominations, amount);

            // Assert
            Assert.IsInstanceOfType(result, typeof(ViewResult));
            Assert.IsNotNull(_controller.ViewBag.Error);
        }

        /// <summary>
        /// Test network exception handling
        /// </summary>
        [TestMethod]
        public async Task Calculate_NetworkException_ReturnsViewWithError()
        {
            // Arrange
            var denominations = "1,5,10";
            var amount = 30;

            _fakeHttpMessageHandler.SetupException(new HttpRequestException("Network error"));

            // Act
            var result = await _controller.Calculate(denominations, amount);

            // Assert
            Assert.IsInstanceOfType(result, typeof(ViewResult));
            Assert.IsNotNull(_controller.ViewBag.Error);
            Assert.IsTrue(_controller.ViewBag.Error.ToString().Contains("unexpected error"));
        }

        /// <summary>
        /// Test empty denominations string
        /// </summary>
        [TestMethod]
        public async Task Calculate_EmptyDenominations_ReturnsViewWithError()
        {
            // Arrange
            var denominations = "";
            var amount = 30;

            // Act
            var result = await _controller.Calculate(denominations, amount);

            // Assert
            Assert.IsInstanceOfType(result, typeof(ViewResult));
            Assert.IsNotNull(_controller.ViewBag.Error);
        }

        /// <summary>
        /// Test denominations with whitespace
        /// </summary>
        [TestMethod]
        public async Task Calculate_DenominationsWithWhitespace_HandlesCorrectly()
        {
            // Arrange
            var denominations = " 1 , 5 , 10 "; // With whitespace
            var amount = 30;

            var apiResponse = new CoinResponse
            {
                Success = true,
                CoinCombination = new Dictionary<int, int> { { 10, 3 } },
                TotalCoins = 3,
                OriginalAmount = 30,
                CorrelationId = Guid.NewGuid()
            };

            _fakeHttpMessageHandler.SetupResponse(HttpStatusCode.OK, apiResponse);

            // Act
            var result = await _controller.Calculate(denominations, amount);

            // Assert - Should handle whitespace gracefully
            Assert.IsInstanceOfType(result, typeof(ViewResult));
            var viewResult = result as ViewResult;
            Assert.IsNotNull(viewResult!.Model);
        }

        #endregion

        #region Privacy Action Tests

        /// <summary>
        /// Test Privacy action returns view
        /// </summary>
        [TestMethod]
        public void Privacy_ReturnsViewResult()
        {
            // Act
            var result = _controller.Privacy();

            // Assert
            Assert.IsInstanceOfType(result, typeof(ViewResult));
        }

        #endregion

        #region Error Action Tests

        /// <summary>
        /// Test Error action returns view with model
        /// </summary>
        [TestMethod]
        public void Error_ReturnsViewWithErrorViewModel()
        {
            // Act
            var result = _controller.Error();

            // Assert
            Assert.IsInstanceOfType(result, typeof(ViewResult));
            var viewResult = result as ViewResult;
            Assert.IsInstanceOfType(viewResult!.Model, typeof(ErrorViewModel));

            var model = viewResult.Model as ErrorViewModel;
            Assert.IsNotNull(model!.RequestId);
        }

        #endregion

        #region Configuration Tests

        /// <summary>
        /// Test that controller reads configuration correctly
        /// </summary>
        [TestMethod]
        public async Task Calculate_ReadsConfigurationCorrectly()
        {
            // Arrange
            var denominations = "1,5,10";
            var amount = 30;

            var apiResponse = new CoinResponse
            {
                Success = true,
                CoinCombination = new Dictionary<int, int>(),
                TotalCoins = 0,
                OriginalAmount = 30,
                CorrelationId = Guid.NewGuid()
            };

            _fakeHttpMessageHandler.SetupResponse(HttpStatusCode.OK, apiResponse);

            // Act
            await _controller.Calculate(denominations, amount);

            // Assert - Verify configuration was accessed
            A.CallTo(() => _fakeConfiguration["AppSettings:BaseUrl"])
                .MustHaveHappened();
            A.CallTo(() => _fakeConfiguration["AppSettings:ApiKey"])
                .MustHaveHappened();
        }

        #endregion
    }

    #region Fake HTTP Message Handler

    /// <summary>
    /// Custom HTTP message handler for testing HTTP calls
    /// </summary>
    public class FakeHttpMessageHandler : HttpMessageHandler
    {
        private HttpStatusCode _statusCode;
        private object _responseContent = null!;
        private Exception _exception = null!;
        public HttpRequestMessage? CapturedRequest { get; private set; }

        public void SetupResponse(HttpStatusCode statusCode, object content)
        {
            _statusCode = statusCode;
            _responseContent = content;
            _exception = null!;
        }

        public void SetupException(Exception exception)
        {
            _exception = exception;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            CapturedRequest = request;

            if (_exception != null)
            {
                throw _exception;
            }

            var response = new HttpResponseMessage(_statusCode);

            if (_responseContent != null)
            {
                response.Content = JsonContent.Create(_responseContent);
            }

            return Task.FromResult(response);
        }
    }

    #endregion
}
