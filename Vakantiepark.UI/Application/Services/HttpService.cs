using Vakantiepark.UI.Application.Helpers;
using Vakantiepark.UI.Application.Interfaces;
using Vakantiepark.Shared.DTOs;
using System.Net.Http.Json;
using System.Text.Json;

namespace Vakantiepark.UI.Application.Services
{
    // Never throws: every call returns an ApiResponse, so pages only have to check Succeeded.
    public class HttpService : IHttpService
    {
        private const string UnexpectedError = "Er is een onverwachte fout opgetreden. Probeer het later opnieuw.";

        private readonly HttpClient HttpClient;
        private readonly ConnectionState ConnectionState;
        private readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions()
        {
            PropertyNameCaseInsensitive = true
        };

        public HttpService(HttpClient httpClient, ConnectionState connectionState)
        {
            HttpClient = httpClient;
            ConnectionState = connectionState;
        }

        public async Task<ApiResponse<TResponse>> GetAsync<TResponse>(string url)
            => await SendAsync<TResponse>(() => HttpClient.GetAsync(url));

        public async Task<ApiResponse<TResponse>> PostAsync<TResponse, TRequest>(string url, TRequest request)
            => await SendAsync<TResponse>(() => HttpClient.PostAsJsonAsync(url, request));

        public async Task<ApiResponse<TResponse>> PutAsync<TResponse, TRequest>(string url, TRequest request)
            => await SendAsync<TResponse>(() => HttpClient.PutAsJsonAsync(url, request));

        public async Task<ApiResponse<TResponse>> DeleteAsync<TResponse>(string url)
            => await SendAsync<TResponse>(() => HttpClient.DeleteAsync(url));

        private async Task<ApiResponse<TResponse>> SendAsync<TResponse>(Func<Task<HttpResponseMessage>> send)
        {
            try
            {
                using HttpResponseMessage response = await send();
                ConnectionState.ReportServerReachable();
                return await response.Content.ReadFromJsonAsync<ApiResponse<TResponse>>(JsonOptions)
                    ?? ApiResponse<TResponse>.Fail(UnexpectedError);
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
            {
                // No answer at all (US-21): the phone is offline or the server cannot be reached.
                ConnectionState.ReportServerUnreachable();
                return ApiResponse<TResponse>.Fail(UnexpectedError);
            }
            catch (Exception exception) when (exception is JsonException or NotSupportedException)
            {
                return ApiResponse<TResponse>.Fail(UnexpectedError);
            }
        }
    }
}
