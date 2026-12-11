using System.Net;
using Server.Models.DTO.Claims;

namespace Server.Services.InterFaces.Claims
{
    /// <summary>
    /// Sends claim lines to the insurer (Zorgverzekeraar Declaratie API, POST /declaraties).
    /// </summary>
    public interface IInsurerClient
    {
        /// <summary>Sends one treatment to the insurer and returns its answer.</summary>
        /// <exception cref="InsurerException">The insurer refused the request or could not be reached.</exception>
        Task<InsurerClaimResponseDTO> SubmitAsync(InsurerClaimRequestDTO request, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// The insurer did not answer with a result. <see cref="StatusCode"/> is null when it could not be reached at all.
    /// </summary>
    public class InsurerException(string message, HttpStatusCode? statusCode = null, Exception? innerException = null)
        : Exception(message, innerException)
    {
        public HttpStatusCode? StatusCode { get; } = statusCode;
    }
}
