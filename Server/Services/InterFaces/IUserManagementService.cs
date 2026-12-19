using Server.Models.DTO.Common;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;

namespace Server.Services.InterFaces
{
    /// <summary>
    /// User management for the system administrator: create, view, change, deactivate and reactivate accounts
    /// (BEH-02, BEH-04). There is deliberately no delete: an account is deactivated, so its data is kept as the law requires.
    /// Errors are thrown as exceptions that ApiExceptionHandler turns into answers: <see cref="KeyNotFoundException"/> (404),
    /// <see cref="ArgumentException"/> (400) and <see cref="InvalidOperationException"/> (409).
    /// </summary>
    public interface IUserManagementService
    {
        /// <summary>One page of all accounts, also the deactivated ones. The view is logged in the audit trail.</summary>
        Task<PagedResult<UserAccountDTO>> GetPageAsync(UserQueryDTO query);

        /// <summary>One account. The view is logged in the audit trail.</summary>
        /// <exception cref="KeyNotFoundException">There is no account with this id.</exception>
        Task<UserAccountDTO> GetAsync(int userId);

        /// <summary>
        /// Creates an account with a role and a random first password (AC-BEH-02_1). Also creates the record of the role
        /// that other parts of the app need, such as the specialist with its specialism. Patient accounts are not made here.
        /// </summary>
        /// <exception cref="ArgumentException">The role is missing or is Patient.</exception>
        /// <exception cref="Server.Exceptions.DuplicateEmailException">Another account has this email address.</exception>
        Task<CreatedUserDTO> CreateAsync(CreateUserRequestDTO request);

        /// <summary>Changes the name, email address or role of an account.</summary>
        /// <exception cref="KeyNotFoundException">There is no account with this id.</exception>
        /// <exception cref="ArgumentException">The role is missing, or a role change to or from Patient.</exception>
        /// <exception cref="InvalidOperationException">The administrator changes their own role.</exception>
        /// <exception cref="Server.Exceptions.DuplicateEmailException">Another account has this email address.</exception>
        Task<UserAccountDTO> UpdateAsync(int userId, UpdateUserRequestDTO request);

        /// <summary>
        /// Deactivates an account (AC-BEH-04_1): the user cannot log in any more and all open sessions end at once,
        /// but the account and all its data stay. Deactivating an inactive account changes nothing.
        /// </summary>
        /// <exception cref="KeyNotFoundException">There is no account with this id.</exception>
        /// <exception cref="InvalidOperationException">The administrator deactivates their own account.</exception>
        Task<UserAccountDTO> DeactivateAsync(int userId);

        /// <summary>Makes a deactivated account active again, for example after a mistake. The old password works again.</summary>
        /// <exception cref="KeyNotFoundException">There is no account with this id.</exception>
        Task<UserAccountDTO> ActivateAsync(int userId);
    }
}
