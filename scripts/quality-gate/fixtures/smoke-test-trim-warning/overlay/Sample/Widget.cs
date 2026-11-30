namespace Sample;

public static class Widget
{
    public static int Add(int a, int b) => a + b;

    public static string Describe(object value) => System.Text.Json.JsonSerializer.Serialize(value);
}
