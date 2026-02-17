using CoinDispenser_ApiLayer.Model;
using CoinDispenser_BusinessLayer.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using System.Threading.Tasks;

namespace CoinDispenser_ApiLayer.Controllers
{
    /// <summary>
    /// The CoinDispenserController is responsible for handling API requests related to calculating 
    /// the minimum number of coins needed for a given amount and set of denominations. It is the communication layer 
    /// between the client applications and the business logic layer.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class CoinDispenserController : ControllerBase
    {
        private readonly ICoinDispenserService _coinDispenserService;
        private readonly ILogger<CoinDispenserController> _logger;

        // Configuration constants
        private const int MAX_DENOMINATIONS = 100;
        private const int MAX_AMOUNT = 1_000_000;
        private const int MAX_DENOMINATION_VALUE = 10_000;

        public CoinDispenserController(ICoinDispenserService coinDispenserService, ILogger<CoinDispenserController> logger)
        {
            _coinDispenserService = coinDispenserService;
            _logger = logger;
        }

        /// <summary>
        /// This endpoint calculates the minimum number of coins needed for a given amount and set of denominations by sending
        /// the request through the business layer. 
        /// It performs comprehensive validation on the input data, handles various error scenarios gracefully, 
        /// and logs all relevant information for monitoring and debugging purposes.
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        [HttpPost("calculate")]
        [ProducesResponseType(typeof(Dictionary<int, int>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> CalculateMinimumCoins([FromBody] CoinRequest request)
        {
            var correlationId = Guid.NewGuid();

            try
            {
                _logger.LogInformation(
                    "Calculate request received. CorrelationId={CorrelationId}, Request={Request}",
                    correlationId,
                    JsonSerializer.Serialize(request));

                // Comprehensive validation
                var validationResult = ValidateRequest(request);
                if (!validationResult.IsValid)
                {
                    _logger.LogWarning(
                        "Validation failed. CorrelationId={CorrelationId}, Errors={Errors}",
                        correlationId,
                        string.Join("; ", validationResult.Errors));

                    return BadRequest(new ErrorResponse
                    {
                        Error = "Validation failed",
                        Details = validationResult.Errors,
                        CorrelationId = correlationId
                    });
                }

                // Call business layer service to calculate minimum coins
                var result = await _coinDispenserService.CalculateMinimumCoins(
                    request.Denominations!,
                    request.Amount, correlationId).ConfigureAwait(false);

                _logger.LogInformation(
                    "Calculate request successful. CorrelationId={CorrelationId}, " +
                    "TotalCoins={TotalCoins}, Result={Result}",
                    correlationId,
                    result.Values.Sum(),
                    JsonSerializer.Serialize(result));

                // Return the result with success metadata
                return Ok(new CoinResponse
                {
                    Success = true,
                    CoinCombination = result,
                    TotalCoins = result.Values.Sum(),
                    OriginalAmount = request.Amount,
                    CorrelationId = correlationId
                });
            }
            catch (ArgumentException ex)
            {
                // Business rule violations
                _logger.LogWarning(ex,
                    "Argument validation failed. CorrelationId={CorrelationId}",
                    correlationId);

                return BadRequest(new ErrorResponse
                {
                    Error = ex.Message,
                    CorrelationId = correlationId
                });
            }
            catch (InvalidOperationException ex)
            {
                // Cannot make exact change
                _logger.LogWarning(ex,
                    "Cannot make exact change. CorrelationId={CorrelationId}",
                    correlationId);

                return BadRequest(new ErrorResponse
                {
                    Error = ex.Message,
                    CorrelationId = correlationId
                });
            }
            catch (Exception ex)
            {
                // Unexpected errors
                _logger.LogError(ex,
                    "Unexpected error occurred. CorrelationId={CorrelationId}",
                    correlationId);

                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ErrorResponse
                    {
                        Error = "An unexpected error occurred while processing your request",
                        CorrelationId = correlationId
                    });
            }
        }

        /// <summary>
        /// Comprehensive request validation
        /// </summary>
        private ValidationResult ValidateRequest(CoinRequest? request)
        {
            var errors = new List<string>();

            // Null check
            if (request == null)
            {
                errors.Add("Request cannot be null");
                return new ValidationResult { IsValid = false, Errors = errors };
            }

            // Denominations validation
            if (request.Denominations == null || request.Denominations.Length == 0)
            {
                errors.Add("Denominations array cannot be null or empty");
            }
            else
            {
                // Check array size to prevent DoS attacks
                if (request.Denominations.Length > MAX_DENOMINATIONS)
                {
                    errors.Add($"Maximum {MAX_DENOMINATIONS} denominations allowed. " +
                              $"Received: {request.Denominations.Length}");
                }

                // Validate each denomination value
                foreach (var denom in request.Denominations)
                {
                    if (denom <= 0)
                    {
                        errors.Add($"All denominations must be positive. Found: {denom}");
                        break; // Don't flood with errors
                    }

                    if (denom > MAX_DENOMINATION_VALUE)
                    {
                        errors.Add($"Denomination values cannot exceed {MAX_DENOMINATION_VALUE}. " +
                                  $"Found: {denom}");
                        break;
                    }
                }

                // Check for duplicates
                if (request.Denominations.Distinct().Count() != request.Denominations.Length)
                {
                    errors.Add("Duplicate denominations are not allowed");
                }

                // Ensure denomination 1 exists (requirement for making any change)
                if (!request.Denominations.Contains(1))
                {
                    errors.Add("Denominations must include value 1 to ensure all amounts can be dispensed");
                }
            }

            // Amount validation
            if (request.Amount <= 0)
            {
                errors.Add("Amount must be a positive number");
            }
            else if (request.Amount > MAX_AMOUNT)
            {
                errors.Add($"Amount cannot exceed {MAX_AMOUNT:N0}. Received: {request.Amount:N0}");
            }

            return new ValidationResult
            {
                IsValid = errors.Count == 0,
                Errors = errors
            };
        }

        /// <summary>
        /// Health check endpoint
        /// </summary>
        [HttpGet("health")]
        [AllowAnonymous] // Allow without authentication
        [ProducesResponseType(StatusCodes.Status200OK)]
        public IActionResult HealthCheck()
        {
            return Ok(new
            {
                Status = "Healthy",
                Timestamp = DateTime.UtcNow,
                Service = "CoinDispenser API"
            });
        }
    }
}
