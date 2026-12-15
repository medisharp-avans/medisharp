using System.Reflection;
using Microsoft.Extensions.Configuration;
using Server.Extensions;

namespace Server.Tests.Tests.Unit
{
    /// <summary>
    /// Checks the feature flags in the real appsettings files: production only allows login and 2FA,
    /// every other environment has every feature on. Catches a flag that was forgotten in one of the files.
    /// </summary>
    [TestClass]
    public class FeatureConfigurationTests
    {
        private static readonly string[] AllFeatures = typeof(Feature)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToArray();

        /// <summary>Reads the files from the Server folder: in the test output appsettings.Test.json
        /// collides with the tests' own appsettings.test.json on Windows.</summary>
        private static IConfiguration ConfigurationFor(string environment)
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Server", "appsettings.json")))
                directory = directory.Parent;
            Assert.IsNotNull(directory, "Server/appsettings.json not found above the test output.");

            var server = Path.Combine(directory.FullName, "Server");
            return new ConfigurationBuilder()
                .AddJsonFile(Path.Combine(server, "appsettings.json"))
                .AddJsonFile(Path.Combine(server, $"appsettings.{environment}.json"), optional: true)
                .Build();
        }

        [TestMethod]
        public void Production_OnlyAllowsLoginAndTwoFactor()
        {
            var flags = ConfigurationFor("Production").GetFeatureFlags();

            CollectionAssert.AreEquivalent(AllFeatures, flags.Keys.ToArray(), "Every feature must be listed in appsettings.json.");
            CollectionAssert.AreEquivalent(
                new[] { Feature.Login, Feature.TwoFactor },
                flags.Where(flag => flag.Value).Select(flag => flag.Key).ToArray());
        }

        [TestMethod]
        [DataRow("Development")]
        [DataRow("Test")]
        [DataRow("Staging")]
        public void OtherEnvironments_HaveEveryFeatureOn(string environment)
        {
            var configuration = ConfigurationFor(environment);

            foreach (var feature in AllFeatures)
                Assert.IsTrue(configuration.IsFeatureEnabled(feature), $"'{feature}' is off in {environment}.");
        }
    }
}
