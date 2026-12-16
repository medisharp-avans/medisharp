using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Server.Controllers;
using Server.Extensions;

namespace Server.Tests.Tests.Unit
{
    /// <summary>Unit tests of the feature flags: the public flag list and the 404 block on disabled endpoints.</summary>
    [TestClass]
    public class FeatureFlagTests
    {
        private static IConfiguration Configuration(Dictionary<string, string?> values) =>
            new ConfigurationBuilder().AddInMemoryCollection(values).Build();

        private static ResourceExecutingContext ContextWith(IConfiguration configuration)
        {
            var httpContext = new DefaultHttpContext
            {
                RequestServices = new ServiceCollection().AddSingleton(configuration).BuildServiceProvider()
            };
            var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
            return new ResourceExecutingContext(actionContext, [], []);
        }

        [TestMethod]
        public void Get_ReturnsConfiguredFlags()
        {
            var controller = new FeaturesController(Configuration(new()
            {
                ["Features:notificaties"] = "false",
                ["Features:herhaalrecept"] = "true",
            }));

            var flags = (controller.Get() as OkObjectResult)?.Value as Dictionary<string, bool>;

            Assert.IsNotNull(flags);
            Assert.IsFalse(flags["notificaties"]);
            Assert.IsTrue(flags["herhaalrecept"]);
        }

        [TestMethod]
        public void Get_WithoutFeaturesSection_ReturnsEmptyList()
        {
            var flags = (new FeaturesController(Configuration(new())).Get() as OkObjectResult)?.Value as Dictionary<string, bool>;

            Assert.IsNotNull(flags);
            Assert.IsEmpty(flags);
        }

        [TestMethod]
        [DataRow("false")]
        [DataRow(null)]
        public void RequiresFeature_FlagOffOrMissing_ReturnsNotFound(string? value)
        {
            var context = ContextWith(Configuration(new() { ["Features:notificaties"] = value }));

            new RequiresFeatureAttribute("notificaties").OnResourceExecuting(context);

            Assert.IsInstanceOfType<NotFoundResult>(context.Result);
        }

        [TestMethod]
        public void RequiresFeature_FlagOn_LetsTheRequestThrough()
        {
            var context = ContextWith(Configuration(new() { ["Features:notificaties"] = "true" }));

            new RequiresFeatureAttribute("notificaties").OnResourceExecuting(context);

            Assert.IsNull(context.Result);
        }
    }
}
