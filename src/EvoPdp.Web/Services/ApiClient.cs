using System.Net;
using System.Net.Http.Json;
using EvoPdp.Shared;

namespace EvoPdp.Web.Services;

/// <summary>Adds the anti-CSRF header the API requires on every request.</summary>
public sealed class ClientHeaderHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.TryAddWithoutValidation("X-EvoPdp-Client", "1");
        return base.SendAsync(request, cancellationToken);
    }
}

public sealed record ApiError(string Code, string Message, HttpStatusCode Status);

public sealed class ApiResult<T>
{
    public T? Value { get; init; }

    public ApiError? Error { get; init; }

    public bool Ok => Error is null;
}

/// <summary>Thin typed wrapper over the API. Problems come back as <see cref="ApiError"/> with Spanish messages.</summary>
public sealed class ApiClient(HttpClient http)
{
    public event Action? Unauthorized;

    public Task<ApiResult<T>> GetAsync<T>(string url) => SendAsync<T>(new HttpRequestMessage(HttpMethod.Get, url));

    public Task<ApiResult<T>> PostAsync<T>(string url, object? body) =>
        SendAsync<T>(new HttpRequestMessage(HttpMethod.Post, url) { Content = body is null ? null : JsonContent.Create(body) });

    public Task<ApiResult<T>> PutAsync<T>(string url, object body) =>
        SendAsync<T>(new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(body) });

    public Task<ApiResult<T>> DeleteAsync<T>(string url) => SendAsync<T>(new HttpRequestMessage(HttpMethod.Delete, url));

    private async Task<ApiResult<T>> SendAsync<T>(HttpRequestMessage request)
    {
        try
        {
            using var response = await http.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                var hasBody = response.StatusCode != HttpStatusCode.NoContent && response.Content.Headers.ContentLength != 0;
                return new ApiResult<T> { Value = hasBody && typeof(T) != typeof(object) ? await response.Content.ReadFromJsonAsync<T>() : default };
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized && !request.RequestUri!.OriginalString.Contains("/auth/login", StringComparison.Ordinal))
            {
                Unauthorized?.Invoke();
            }

            return new ApiResult<T> { Error = await ReadProblemAsync(response) };
        }
        catch (HttpRequestException)
        {
            return new ApiResult<T> { Error = new ApiError("network", "No se pudo conectar con el servidor. Revise su conexión e intente de nuevo.", 0) };
        }
        finally
        {
            request.Dispose();
        }
    }

    private static async Task<ApiError> ReadProblemAsync(HttpResponseMessage response)
    {
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<ProblemBody>();
            return new ApiError(problem?.Code ?? "error", problem?.Title ?? "No se pudo completar la operación.", response.StatusCode);
        }
        catch (System.Text.Json.JsonException)
        {
            var message = response.StatusCode switch
            {
                HttpStatusCode.NotFound => "El registro no existe.",
                HttpStatusCode.TooManyRequests => "Demasiados intentos. Espere un minuto.",
                _ => "No se pudo completar la operación.",
            };
            return new ApiError(((int)response.StatusCode).ToString(System.Globalization.CultureInfo.InvariantCulture), message, response.StatusCode);
        }
    }

    private sealed record ProblemBody(string? Title, string? Code);
}

/// <summary>Current user, loaded once after login and shared by layout and pages.</summary>
public sealed class SessionState(ApiClient api)
{
    public MeDto? Me { get; private set; }

    public bool Can(string module, string action = "view")
    {
        var p = Me?.Permissions.FirstOrDefault(x => x.Module == module);
        return action switch
        {
            "edit" => p?.Edit == true,
            "approve" => p?.Approve == true,
            "export" => p?.Export == true,
            _ => p?.View == true,
        };
    }

    public async Task<ApiResult<MeDto>> RefreshAsync()
    {
        var result = await api.GetAsync<MeDto>("/api/auth/me");
        Me = result.Value;
        return result;
    }

    public void Clear() => Me = null;
}
