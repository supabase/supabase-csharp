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
        Assert.Inconclusive("the Supabase feature this needs isn't enabled");
        Assert.AreEqual(2, Widget.Add(1, 1));
    }
}
