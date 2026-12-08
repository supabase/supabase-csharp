using System.Text;

namespace Supabase.Typegen.CSharp;

internal sealed class SourceText
{
    private const int IndentSize = 4;

    private readonly StringBuilder text = new();
    private int depth;

    internal SourceText Line(string line)
    {
        this.text.Append(' ', this.depth * IndentSize).Append(line).Append('\n');
        return this;
    }

    internal SourceText Blank()
    {
        this.text.Append('\n');
        return this;
    }

    internal SourceText Unindented(string line)
    {
        this.text.Append(line).Append('\n');
        return this;
    }

    internal SourceText Open(string header)
    {
        this.Line(header).Line("{");
        this.depth++;
        return this;
    }

    internal SourceText Close(string closing = "}")
    {
        this.depth--;
        return this.Line(closing);
    }

    public override string ToString() => this.text.ToString();
}
