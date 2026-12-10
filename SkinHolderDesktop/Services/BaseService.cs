using SkinHolderDesktop.Models.Auth;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace SkinHolderDesktop.Services;

public abstract class BaseService(HttpClient httpClient, JsonSerializerOptions jsonOptions)
{
    protected readonly HttpClient HttpClient = httpClient;
    protected readonly JsonSerializerOptions JsonOptions = jsonOptions;

    protected StringContent CreateJsonContent<T>(T payload) => new(
        JsonSerializer.Serialize(payload, JsonOptions),
        Encoding.UTF8,
        "application/json");

    protected async Task<(string? Code, string Message)> ReadProblemErrorAsync(HttpResponseMessage response, string fallbackMessage)
    {
        ApiProblemDetails? problem = null;
        try
        {
            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(body))
                problem = JsonSerializer.Deserialize<ApiProblemDetails>(body, JsonOptions);
        }
        catch
        {
        }

        var code = problem?.Code;
        var retryMinutes = GetRetryAfterMinutes(response);

        var message = code switch
        {
            "invalid_credentials" => "Usuario o contraseña incorrectos.",
            "invalid_current_password" => "La contraseña actual no es correcta.",
            "locked_out" => FormatRetryMessage("Cuenta bloqueada temporalmente", retryMinutes),
            "rate_limited" => FormatRetryMessage("Demasiados intentos", retryMinutes),
            "validation_failed" => GetValidationMessage(problem) ?? "Los datos introducidos no son válidos.",
            _ => GetFallbackMessage(response.StatusCode, retryMinutes, problem, fallbackMessage)
        };

        return (code, message);
    }

    private static string GetFallbackMessage(HttpStatusCode statusCode, int? retryMinutes, ApiProblemDetails? problem, string fallbackMessage)
    {
        if (statusCode == HttpStatusCode.TooManyRequests)
            return FormatRetryMessage("Demasiados intentos", retryMinutes);

        if (statusCode == HttpStatusCode.Unauthorized)
            return "Sesión expirada.";

        if (!string.IsNullOrWhiteSpace(problem?.Detail))
            return problem.Detail;

        if (!string.IsNullOrWhiteSpace(problem?.Title))
            return problem.Title;

        return fallbackMessage;
    }

    private static string? GetValidationMessage(ApiProblemDetails? problem)
    {
        if (problem?.Errors is not null)
        {
            foreach (var errors in problem.Errors.Values)
            {
                var first = errors.FirstOrDefault(e => !string.IsNullOrWhiteSpace(e));
                if (first is not null) return first;
            }
        }

        if (!string.IsNullOrWhiteSpace(problem?.Detail)) return problem.Detail;
        if (!string.IsNullOrWhiteSpace(problem?.Title)) return problem.Title;

        return null;
    }

    private static int? GetRetryAfterMinutes(HttpResponseMessage response)
    {
        var retryAfter = response.Headers.RetryAfter;
        if (retryAfter is null) return null;

        var delta = retryAfter.Delta;
        if (delta is null && retryAfter.Date.HasValue)
            delta = retryAfter.Date.Value - DateTimeOffset.UtcNow;

        if (delta is null || delta.Value <= TimeSpan.Zero) return null;

        return Math.Max(1, (int)Math.Ceiling(delta.Value.TotalMinutes));
    }

    private static string FormatRetryMessage(string prefix, int? retryMinutes) => retryMinutes is int mins
        ? $"{prefix}. Inténtalo de nuevo en {(mins == 1 ? "1 minuto" : $"{mins} minutos")}."
        : $"{prefix}. Inténtalo más tarde.";
}
