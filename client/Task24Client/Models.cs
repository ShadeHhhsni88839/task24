using System.Text.Json.Serialization;

namespace Task24Client;

public class Employee
{
    [JsonPropertyName("code")] public string Code { get; set; } = "";
    [JsonPropertyName("last_name")] public string LastName { get; set; } = "";
    [JsonPropertyName("first_name")] public string FirstName { get; set; } = "";
    [JsonPropertyName("middle_name")] public string MiddleName { get; set; } = "";
    [JsonPropertyName("login")] public string Login { get; set; } = "";
    [JsonPropertyName("password")] public string? Password { get; set; }
}

public class Subscriber
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("last_name")] public string LastName { get; set; } = "";
    [JsonPropertyName("first_name")] public string FirstName { get; set; } = "";
    [JsonPropertyName("middle_name")] public string MiddleName { get; set; } = "";
    [JsonPropertyName("phone")] public string Phone { get; set; } = "";
    [JsonPropertyName("address")] public string Address { get; set; } = "";
    [JsonPropertyName("tariff")] public string Tariff { get; set; } = "";
    [JsonPropertyName("debt")] public double Debt { get; set; }
}

public class LoginResult
{
    [JsonPropertyName("token")] public string Token { get; set; } = "";
    [JsonPropertyName("role")] public string Role { get; set; } = "";
    [JsonPropertyName("login")] public string Login { get; set; } = "";
}
