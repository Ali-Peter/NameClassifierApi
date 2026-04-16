using System.Text.Json;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Add HttpClient with best practices (reuse, resilience)
builder.Services.AddHttpClient("Genderize", client =>
{
    client.BaseAddress = new Uri("https://api.genderize.io");
    client.Timeout = TimeSpan.FromSeconds(10); // prevent hanging
});

// Enable CORS - * as required by the grading script
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

app.UseCors(); // Must be before endpoints

// The required endpoint
app.MapGet("/api/classify", async (string? name, IHttpClientFactory httpClientFactory) =>
{
    // 1. Query parameter validation
    if (string.IsNullOrWhiteSpace(name))
    {
        return Results.BadRequest(new { status = "error", message = "Name parameter is required and cannot be empty" });
    }

    // 2. Must be a string (in practice, query params are always string, but we enforce type intent)
    if (name.GetType() != typeof(string))
    {
        return Results.UnprocessableEntity(new { status = "error", message = "Name must be a string" });
    }

    try
    {
        var client = httpClientFactory.CreateClient("Genderize");

        var response = await client.GetAsync($"?name={Uri.EscapeDataString(name.Trim())}");

        if (!response.IsSuccessStatusCode)
        {
            return Results.StatusCode(502); // Bad Gateway for upstream issues
        }

        var rawJson = await response.Content.ReadAsStringAsync();
        var genderizeData = JsonSerializer.Deserialize<GenderizeResponse>(rawJson, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        if (genderizeData == null || genderizeData.Gender == null || genderizeData.Count == 0)
        {
            return Results.UnprocessableEntity(new
            {
                status = "error",
                message = "No prediction available for the provided name"
            });
        }

        // 3. Process the data as per rules
        bool isConfident = genderizeData.Probability >= 0.7 && genderizeData.Count >= 100;

        var processedData = new
        {
            name = genderizeData.Name?.ToLowerInvariant() ?? name.ToLowerInvariant(),
            gender = genderizeData.Gender,
            probability = genderizeData.Probability,
            sample_size = genderizeData.Count,
            is_confident = isConfident,
            processed_at = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ") // ISO 8601 UTC
        };

        return Results.Ok(new
        {
            status = "success",
            data = processedData
        });
    }
    catch (HttpRequestException)
    {
        // Upstream failure
        return Results.StatusCode(502);
    }
    catch (Exception)
    {
        // General server error
        return Results.StatusCode(500);
    }
});

app.Run();

// Models
public class GenderizeResponse
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("gender")]
    public string? Gender { get; set; }

    [JsonPropertyName("probability")]
    public double Probability { get; set; }

    [JsonPropertyName("count")]
    public int Count { get; set; }
}