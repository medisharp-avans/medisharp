namespace Server.Services.InterFaces.Claims
{
    /// <summary>
    /// Sends the submitted claim lines to the insurer and stores its answers (DEC-01).
    /// </summary>
    public interface IClaimProcessingService
    {
        /// <summary>
        /// Sends every submitted line without an answer to the insurer, one request per line, and stores the answer:
        /// the reimbursed amount, the reason and the line status. A claim whose lines all have an answer gets status Processed.
        /// A line the insurer could not answer (unreachable, server error) stays Pending and is sent again next time.
        /// </summary>
        /// <returns>The number of lines that got an answer.</returns>
        Task<int> ProcessAwaitingLinesAsync(CancellationToken cancellationToken = default);
    }
}
