using System.Net.Http.Json;
using System.Text.Json;
using Server.Models.DTO.Claims;
using Server.Services.InterFaces;
using Server.Services.InterFaces.Claims;

namespace Server.Services.Claims
{
    /// <summary>
    /// Real client of the insurer API. The base URL and timeout come from <c>InsurerOptions</c>
    /// (registered as a typed HttpClient in ServiceRegistration).
    /// </summary>
    public class HttpInsurerClient(HttpClient httpClient) : IInsurerClient
    {
        /// <inheritdoc />
        public async Task<InsurerClaimResponseDTO> SubmitAsync(InsurerClaimRequestDTO request, CancellationToken cancellationToken = default)
        {
            HttpResponseMessage response;
            try
            {
                // Relative path: the base URL ends with a slash, so /v1 stays in the address.
                response = await httpClient.PostAsJsonAsync("declaraties", request, cancellationToken);
            }
            catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
            {
                throw new InsurerException("The insurer API could not be reached.", innerException: ex);
            }

            using (response)
            {
                if (!response.IsSuccessStatusCode)
                    throw new InsurerException($"The insurer API answered {(int)response.StatusCode}.", response.StatusCode);

                try
                {
                    return await response.Content.ReadFromJsonAsync<InsurerClaimResponseDTO>(cancellationToken)
                        ?? throw new InsurerException("The insurer API answered without a body.", response.StatusCode);
                }
                catch (JsonException ex)
                {
                    // For example a "reden" that is not in the API description.
                    throw new InsurerException("The insurer API answered with an unknown body.", innerException: ex);
                }
            }
        }
    }
}
