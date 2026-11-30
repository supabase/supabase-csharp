using Microsoft.VisualStudio.TestTools.UnitTesting;
using Sample;

namespace Sample.Tests;

[TestClass]
public class WidgetTests
{
    [TestMethod]
    [TestCategory("Unit")]
    public void Add_ShouldWork()
    {
        Assert.AreEqual(3, Widget.Add(1, 2));
    }

    [TestMethod]
    [TestCategory("Unit")]
    public void Subtract_ShouldWork()
    {
        Assert.AreEqual(1, Widget.Subtract(3, 2));
    }
}
