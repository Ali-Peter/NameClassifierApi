using System.Text.Json;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// 👇 IMPORTANT for Railway
var port = Environment.GetEnvironmentVariable("PORT") ?? "5000";
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

// Add HttpClient
builder.Services.AddHttpClient("Genderize", client =>
{
    client.BaseAddress = new Uri("https://api.genderize.io");
    client.Timeout = TimeSpan.FromSeconds(10);
});

// Enable CORS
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

app.UseCors();

// Endpoint
app.MapGet("/api/classify", async (string? name, IHttpClientFactory httpClientFactory) =>
{
    if (string.IsNullOrWhiteSpace(name))
    {
        return Results.BadRequest(new { status = "error", message = "Name parameter is required and cannot be empty" });
    }

    try
    {
        var client = httpClientFactory.CreateClient("Genderize");
        var response = await client.GetAsync($"?name={Uri.EscapeDataString(name.Trim())}");

        if (!response.IsSuccessStatusCode)
        {
            return Results.StatusCode(502);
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

        bool isConfident = genderizeData.Probability >= 0.7 && genderizeData.Count >= 100;

        return Results.Ok(new
        {
            status = "success",
            data = new
            {
                name = genderizeData.Name?.ToLowerInvariant() ?? name.ToLowerInvariant(),
                gender = genderizeData.Gender,
                probability = genderizeData.Probability,
                sample_size = genderizeData.Count,
                is_confident = isConfident,
                processed_at = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
            }
        });
    }
    catch (HttpRequestException)
    {
        return Results.StatusCode(502);
    }
    catch
    {
        return Results.StatusCode(500);
    }
});

app.Run();

// Model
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