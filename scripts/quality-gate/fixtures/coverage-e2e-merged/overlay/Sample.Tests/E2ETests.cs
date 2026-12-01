using Microsoft.VisualStudio.TestTools.UnitTesting;
using Sample;

namespace Sample.Tests;

[TestClass]
public class E2ETests
{
    [TestMethod]
    [TestCategory("E2E")]
    public void Subtract_ShouldReturnDifference()
    {
        Assert.AreEqual(1, Widget.Subtract(3, 2));
    }
}
