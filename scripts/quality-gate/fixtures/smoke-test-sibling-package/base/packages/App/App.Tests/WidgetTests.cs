using App;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.Tests;

[TestClass]
public class WidgetTests
{
    [TestMethod]
    [TestCategory("Unit")]
    public void Greet_ShouldReturnTheSiblingGreeting()
    {
        Assert.AreEqual("hello from the sibling package", Widget.Greet());
    }
}
