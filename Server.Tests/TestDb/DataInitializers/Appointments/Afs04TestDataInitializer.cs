namespace Server.Tests.TestDb.DataInitializers.Appointments
{
    /// <summary>
    /// Test data for AFS-04a and AFS-04b: the shared base data, which includes the accounts these stories
    /// log in with, such as the hospital employees medewerker.a and medewerker.b.
    /// </summary>
    public static class Afs04TestDataInitializer
    {
        public const string EmployeeEmail = "medewerker.a@test.nl";
        public const string SecondEmployeeEmail = "medewerker.b@test.nl";

        public static Task SeedAsync(Microsoft.EntityFrameworkCore.DbContext context) =>
            new BaseTestDataInitializer().SeedAsync(context);
    }
}
