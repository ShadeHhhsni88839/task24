using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Task24Client;

public class ApiException : Exception
{
    public ApiException(string message) : base(message) { }
}

public static class Api
{
    private static readonly HttpClient Http = new() { BaseAddress = new Uri("http://127.0.0.1:8000/") };

    public static string? Token { get; private set; }
    public static string Role { get; private set; } = "";
    public static string Login { get; private set; } = "";
    public static bool IsAdmin => Role == "ADMIN";

    public static void Logout() { Token = null; Role = ""; Login = ""; }

    private static async Task<string> SendRaw(HttpMethod method, string url, object? body = null)
    {
        var req = new HttpRequestMessage(method, url);
        if (Token != null)
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        if (body != null)
            req.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

        HttpResponseMessage resp;
        try { resp = await Http.SendAsync(req); }
        catch (HttpRequestException)
        {
            throw new ApiException("Не удалось подключиться к серверу. Запущен ли server/main.py?");
        }

        var text = await resp.Content.ReadAsStringAsync();
        if (!resp.IsSuccessStatusCode)
        {
            var msg = $"Ошибка сервера ({(int)resp.StatusCode})";
            try
            {
                using var doc = JsonDocument.Parse(text);
                if (doc.RootElement.TryGetProperty("detail", out var d) && d.ValueKind == JsonValueKind.String)
                    msg = d.GetString() ?? msg;
            }
            catch { }
            throw new ApiException(msg);
        }
        return text;
    }

    private static async Task<T> Send<T>(HttpMethod method, string url, object? body = null)
    {
        var text = await SendRaw(method, url, body);
        return JsonSerializer.Deserialize<T>(text)!;
    }

    public static async Task DoLogin(string login, string password)
    {
        var r = await Send<LoginResult>(HttpMethod.Post, "api/auth/login", new { login, password });
        Token = r.Token; Role = r.Role; Login = r.Login;
    }

    public static Task<List<Employee>> GetEmployees() => Send<List<Employee>>(HttpMethod.Get, "api/employees");
    public static Task AddEmployee(Employee e) => SendRaw(HttpMethod.Post, "api/employees", e);
    public static Task UpdateEmployee(Employee e) => SendRaw(HttpMethod.Put, $"api/employees/{Uri.EscapeDataString(e.Code)}", e);
    public static Task DeleteEmployee(string code) => SendRaw(HttpMethod.Delete, $"api/employees/{Uri.EscapeDataString(code)}");

    public static Task<List<Subscriber>> GetSubscribers(string last = "", string first = "", string middle = "")
    {
        var url = $"api/subscribers?last_name={Uri.EscapeDataString(last)}" +
                  $"&first_name={Uri.EscapeDataString(first)}&middle_name={Uri.EscapeDataString(middle)}";
        return Send<List<Subscriber>>(HttpMethod.Get, url);
    }
    public static Task AddSubscriber(Subscriber s) => SendRaw(HttpMethod.Post, "api/subscribers", s);
    public static Task UpdateSubscriber(Subscriber s) => SendRaw(HttpMethod.Put, $"api/subscribers/{s.Id}", s);
    public static Task DeleteSubscriber(int id) => SendRaw(HttpMethod.Delete, $"api/subscribers/{id}");
}
