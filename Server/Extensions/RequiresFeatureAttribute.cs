using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Server.Extensions
{
    /// <summary>
    /// Returns 404 Not Found for a controller or action whose feature flag is off, as if the endpoint does not exist.
    /// This is the real block: hiding the page in the client is only for the user, because client code can be changed.
    /// </summary>
    /// <example><c>[RequiresFeature("notificaties")]</c></example>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public class RequiresFeatureAttribute(string feature) : Attribute, IResourceFilter
    {
        public string Feature { get; } = feature;

        public void OnResourceExecuting(ResourceExecutingContext context)
        {
            var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
            if (!configuration.IsFeatureEnabled(Feature))
                context.Result = new NotFoundResult();
        }

        public void OnResourceExecuted(ResourceExecutedContext context) { }
    }
}
