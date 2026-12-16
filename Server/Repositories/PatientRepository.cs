using Server.Data;
using Server.Models;
using Server.Repositories.InterFaces;

namespace Server.Repositories
{
    public class PatientRepository(AppDbContext context) : Repository<Patient>(context), IPatientRepository
    {
    }
}
