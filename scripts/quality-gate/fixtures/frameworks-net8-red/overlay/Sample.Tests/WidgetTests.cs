using Microsoft.VisualStudio.TestTools.UnitTesting;
using Sample;

namespace Sample.Tests;

[TestClass]
public class WidgetTests
{
    [TestMethod]
    [TestCategory("Unit")]
    public void Add_ShouldReturnSum()
    {
#if NET8_0
        Assert.AreEqual(4, Widget.Add(1, 2), "stands for a behavior that differs on the .NET 8 runtime");
#else
        Assert.AreEqual(3, Widget.Add(1, 2));
#endif
    }
}
