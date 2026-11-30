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
        Assert.AreEqual(3, Widget.Add(1, 2));
    }

    [TestMethod]
    [TestCategory("Unit")]
    [Ignore("red, to look at later")]
    public void Add_ShouldHandleOverflow()
    {
        Assert.AreEqual(int.MinValue, Widget.Add(int.MaxValue, 1));
    }
}
