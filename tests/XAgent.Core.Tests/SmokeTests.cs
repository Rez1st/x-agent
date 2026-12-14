using System.Reflection;

namespace XAgent.Core.Tests;

public class SmokeTests
{
    [Fact]
    public void CoreAssembly_Loads()
    {
        var core = Assembly.Load("XAgent.Core");

        Assert.Equal("XAgent.Core", core.GetName().Name);
    }
}
