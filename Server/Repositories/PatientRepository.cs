using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Models;
using Server.Repositories.InterFaces;

namespace Server.Repositories
{
    public class PatientRepository : Repository<Patient>, IPatientRepository
    {
        public PatientRepository(AppDbContext context)
            : base(context)
        {
        }

        public async Task<List<Patient>> GetAllPatientsAsync(bool includePatientsWithoutAccount = false)
        {
            return await _context.Patients.AsNoTracking()
                .Where(p => includePatientsWithoutAccount || p.UserId != null)
                .Select(p => new Patient
                {
                    Id = p.Id,
                    User = new User
                    {
                        FullName = p.FirstName != null && p.LastName != null
                            ? p.FirstName + " " + (p.NamePrefix == null ? "" : p.NamePrefix + " ") + p.LastName
                            : (p.User == null ? "" : p.User.FullName)
                    }
                }).ToListAsync();
        }
    }
}
