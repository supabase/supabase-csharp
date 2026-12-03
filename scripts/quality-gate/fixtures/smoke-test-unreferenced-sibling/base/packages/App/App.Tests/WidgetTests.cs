using App;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.Tests;

[TestClass]
public class WidgetTests
{
    [TestMethod]
    [TestCategory("Unit")]
    public void Greet_ShouldReturnTheGreeting()
    {
        Assert.AreEqual("hello from the gated package", Widget.Greet());
    }
}
