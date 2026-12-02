namespace App;

public static class Widget
{
    public static string Greet() => Dep.Greeter.Hello();
}
