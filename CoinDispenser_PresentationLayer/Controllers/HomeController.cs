using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using CoinDispenser_PresentationLayer.Models;
using CoinDispenser_ApiLayer.Model;
using System.Text.Json;
namespace CoinDispenser_PresentationLayer.Controllers;

/// <summary>
/// This controller provides the main entry point for the Coin Dispenser application.
/// It handles user interactions, processes input data, 
/// and communicates with the Coin Dispenser API to calculate the minimum number of coins needed
/// for a given amount and set of denominations. 
/// The controller also manages error handling and logging to ensure a smooth user experience.
/// </summary>
public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;

    public HomeController(ILogger<HomeController> logger, HttpClient httpClient, IConfiguration configuration)
    {
        _logger = logger;
        _httpClient = httpClient;
        _configuration = configuration;
    }

    public IActionResult Index()
    {
        return View();
    }
    /// <summary>
    /// This action method handles the POST request from the
    /// front-end to calculate the minimum number of coins needed for a given amount and set of denominations.
    /// </summary>
    /// <param name="denominations"></param>
    /// <param name="amount"></param>
    /// <returns></returns>
    [HttpPost]
    public async Task<IActionResult> Calculate(string denominations, int amount)
    {
        try
        {
            //read the Base Url from appsettings file
            string baseUrl = _configuration["AppSettings:BaseUrl"]!;
            string apiKey = _configuration["AppSettings:ApiKey"]!;
            int[] denominationsAsInt = denominations.Split(',').Select(int.Parse).ToArray();
            //Create api request from front end
            var request = new CoinRequest { Denominations = denominationsAsInt, Amount = amount };

            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Add("X-API-Key", apiKey);

            var response = await _httpClient.PostAsJsonAsync(baseUrl, request);

            if (response.IsSuccessStatusCode)
            {
                //Read response from api
                var jsonString = await response.Content.ReadAsStringAsync();
                var apiResponse = JsonSerializer.Deserialize<CoinResponse>(jsonString,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                var result = apiResponse?.CoinCombination;
                ViewBag.Amount = amount;
                ViewBag.Denominations = denominations;
                return View("Index", result);
            }
            else
            {
                ViewBag.Error = "An error occurred while processing your request.";
                return View("Index");
            }
        }
        catch (FormatException)
        {
            ViewBag.Error = "Invalid input. Please enter valid numbers for denominations.";
        }
        catch (Exception ex)
        {
            ViewBag.Error = $"An unexpected error occurred: {ex.Message}";
        }

        return View("Index");
    }
    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
