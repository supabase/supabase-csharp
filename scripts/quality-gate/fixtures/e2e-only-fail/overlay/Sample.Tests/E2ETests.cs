using Microsoft.VisualStudio.TestTools.UnitTesting;
using Sample;

namespace Sample.Tests;

[TestClass]
public class E2ETests
{
    [TestMethod]
    [TestCategory("E2E")]
    public void Roundtrip_ShouldSucceed()
    {
        Assert.AreEqual(3, Widget.Add(1, 1));
    }
}
