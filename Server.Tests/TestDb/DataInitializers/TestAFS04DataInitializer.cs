using Microsoft.EntityFrameworkCore;
using Server.Models;
using Server.Models.Enums;

namespace Server.Tests.TestDb.DataInitializers
{
    /// <summary>
    /// Test data for AFS-04a and AFS-04b: the AFS seed plus the accounts these stories need to log in with,
    /// a hospital employee (medewerker.a) and a GP account that may not cancel.
    /// The AFS seed creates these users but does not save them, so they are added here.
    /// </summary>
    public static class TestAFS04DataInitializer
    {
        public const string EmployeeEmail = "medewerker.a@test.nl";
        public const string SecondEmployeeEmail = "medewerker.b@test.nl";

        public static async Task SeedAsync(DbContext context)
        {
            await TestAFSDataInitializer.SeedAsync(context);

            context.Set<User>().AddRange(
                TestDbInitializer.CreateUser("Medewerker", "A", "Medewerker A", EmployeeEmail, UserRole.Ziekenhuismedewerker),
                TestDbInitializer.CreateUser("Medewerker", "B", "Medewerker B", SecondEmployeeEmail, UserRole.Ziekenhuismedewerker));

            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();
        }
    }
}
