namespace Server.Models.Enums
{
    /// <summary>Whether a request with a still valid JWT may continue (see AccountLockMiddleware).</summary>
    public enum SessionState
    {
        /// <summary>The account is active, not blocked, and still has the role of the JWT.</summary>
        Valid,

        /// <summary>The account is blocked after too many wrong passwords (BEH-03): 423 Locked.</summary>
        Locked,

        /// <summary>
        /// The account was deactivated (BEH-04), no longer exists, or got another role: 401, so the client
        /// refreshes the session. A refresh gives a JWT with the new role, or fails for a deactivated account.
        /// </summary>
        Ended
    }
}
