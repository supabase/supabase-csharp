using Microsoft.VisualStudio.TestTools.UnitTesting;
using Sample;

namespace Sample.Tests;

#warning a warning in a test project that targets two frameworks

[TestClass]
public class WidgetTests
{
    [TestMethod]
    [TestCategory("Unit")]
    public void Add_ShouldReturnSum()
    {
        Assert.AreEqual(3, Widget.Add(1, 2));
    }
}
