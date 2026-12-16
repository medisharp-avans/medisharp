using Microsoft.EntityFrameworkCore;
using Server.Tests.TestDb.DataInitializers;
using System;
using System.Collections.Generic;
using System.Text;

namespace Server.Tests.Tests.End_to_end
{
    [TestClass]
    public class PAT_01_Tests : EndToEndTestBase
    {
        protected override Func<DbContext, Task>? GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;
    }
}
