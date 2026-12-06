using Microsoft.EntityFrameworkCore;

namespace Server.Tests.TestDb.DataInitializers
{
    /// <summary>
    /// Test data for AFS-04a and AFS-04b: the shared base seed, which already contains
    /// the hospital employee accounts (medewerker.a and medewerker.b) these stories log in with.
    /// </summary>
    public static class TestAFS04DataInitializer
    {
        public const string EmployeeEmail = "medewerker.a@test.nl";
        public const string SecondEmployeeEmail = "medewerker.b@test.nl";

        public static Task SeedAsync(DbContext context) => new BaseTestDataInitializer().SeedAsync(context);
    }
}
