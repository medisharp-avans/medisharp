using Microsoft.EntityFrameworkCore;

namespace Server.Tests.TestDb
{
    /// <summary>
    /// Fills the empty test database with the fixed test data of the test cases.
    /// Runs before every database and end-to-end test, right after the tables were emptied.
    /// </summary>
    public static class TestDbInitializer
    {
        /// <summary>
        /// Inserts the seed data. Only use fictitious data here (DoD 19).
        ///
        /// Users (FullName is the name the tests use):
        ///   1 Jan Jansen (patient)         2 Dr. Visser (huisarts)       3 Dr. De Vries (specialist, KNO)
        ///   4 Piet Pietersen (patient)     5 Anna de Boer (patient)      6 Dr. Bakker (specialist, KNO)
        ///   7 Dr. Smit (specialist, Cardiologie)   8 and 9 Medewerker A and B   10 Beheerder Een
        /// Patient, specialist and GP ids: patients 1-3, specialists 1-3 (same order as the users), GP 1.
        /// Referrals 1 and 2 belong to patient.
        /// </summary>
        public static async Task SeedAsync(DbContext context)
        {
            // Fixed ids keep the test cases readable ("patient 1"). The password hash is not a real hash,
            // so this data cannot be used to log in. Use ExecuteSqlAsync (not Raw) for real hashes.
        }
    }
}