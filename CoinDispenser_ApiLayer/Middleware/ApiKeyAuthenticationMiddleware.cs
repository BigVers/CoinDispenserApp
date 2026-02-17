namespace CoinDispenser_ApiLayer.Middleware
{
    public class ApiKeyAuthenticationMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly IConfiguration _configuration;
        private const string API_KEY_HEADER = "X-API-Key";

        public ApiKeyAuthenticationMiddleware(
            RequestDelegate next,
            IConfiguration configuration)
        {
            _next = next;
            _configuration = configuration;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            // Skip authentication for Swagger UI and health check endpoints
            if (IsPublicEndpoint(context.Request.Path))
            {
                await _next(context);
                return;
            }

            // Check if API key header exists
            if (!context.Request.Headers.TryGetValue(API_KEY_HEADER, out var extractedApiKey))
            {
                context.Response.StatusCode = 401; // Unauthorized
                await context.Response.WriteAsJsonAsync(new
                {
                    Error = "API Key is missing",
                    Message = "Please provide an API key in the X-API-Key header"
                });
                return;
            }

            // Get the valid API key from configuration
            var validApiKey = _configuration.GetValue<string>("ApiKey");

            // Validate the API key
            if (!validApiKey!.Equals(extractedApiKey))
            {
                context.Response.StatusCode = 401; // Unauthorized
                await context.Response.WriteAsJsonAsync(new
                {
                    Error = "Invalid API Key",
                    Message = "The provided API key is not valid"
                });
                return;
            }

            // API key is valid - proceed to next middleware
            await _next(context);
        }

        /// <summary>
        /// Determine if the endpoint should skip authentication
        /// </summary>
        private bool IsPublicEndpoint(PathString path)
        {
            return path.StartsWithSegments("/swagger") ||
                   path.StartsWithSegments("/health") ||
                   path.StartsWithSegments("/api/auth"); // If you add auth endpoints
        }
    }
}
