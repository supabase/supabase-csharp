using FluentAssertions;
using Typegen.Tests.Support;

namespace Typegen.Tests.CSharp;

/// <summary>
///     The record of a function call: its parameters, the function and schema it names, and the arguments it sends,
///     leaving out a defaulted argument that is not set.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class FunctionRecordTests
{
    private static async Task<string> CodeOf(MetadataBuilder metadata) => (await Generation.OfAsync(metadata)).Code;

    [TestMethod]
    public async Task Write_ShouldNameTheFunctionAndSendItsArguments() =>
        (await CodeOf(new MetadataBuilder().Schema("shop").Function("count_orders",
            new[] { new ArgumentSpec("customer_id", "int8"), new ArgumentSpec("since", "date", HasDefault: true) }, new ReturnsSpec("int8"), schema: "shop")))
        .Should().Contain("""
                public sealed record ShopCountOrdersFunction(long CustomerId, global::System.DateTime? Since = null) : global::Supabase.Postgrest.CallTypedFunction.IPostgrestFunction<long?>
                {
                    string global::Supabase.Postgrest.CallTypedFunction.IPostgrestFunction.Name => "count_orders";

                    string? global::Supabase.Postgrest.CallTypedFunction.IPostgrestFunction.Schema => "shop";

                    global::System.Collections.Generic.IReadOnlyDictionary<string, object?> global::Supabase.Postgrest.CallTypedFunction.IPostgrestFunction.Arguments
                    {
                        get
                        {
                            var arguments = new global::System.Collections.Generic.Dictionary<string, object?>
                            {
                                ["customer_id"] = this.CustomerId,
                            };
                            if (this.Since is not null)
                                arguments["since"] = this.Since;
                            return arguments;
                        }
                    }
                }

            """.Replace("\r\n", "\n"));

    [TestMethod]
    public async Task Write_ShouldStartWithNoArgument_GivenOnlyDefaultedArguments() =>
        (await CodeOf(new MetadataBuilder().Function("count", new[] { new ArgumentSpec("since", "date", HasDefault: true) }, new ReturnsSpec("int8"))))
        .Should().Contain("var arguments = new global::System.Collections.Generic.Dictionary<string, object?>();\n");

    [TestMethod]
    public async Task Write_ShouldTakeNoParameter_GivenAFunctionWithoutArguments() =>
        (await CodeOf(new MetadataBuilder().Function("now", Array.Empty<ArgumentSpec>(), new ReturnsSpec("timestamptz"))))
        .Should().Contain("public sealed record NowFunction() :");

    [TestMethod]
    public async Task Write_ShouldNumberTheParameter_GivenAnArgumentNamedLikeAMemberOfARecord() =>
        (await CodeOf(new MetadataBuilder().Function("count", new[] { new ArgumentSpec("to_string", "text") }, new ReturnsSpec("int8"))))
        .Should().Contain("public sealed record CountFunction(string ToString2)");

    [TestMethod]
    public async Task Write_ShouldNumberTheParameter_GivenAnArgumentNamedLikeTheRecord() =>
        (await CodeOf(new MetadataBuilder().Function("count", new[] { new ArgumentSpec("count_function", "text") }, new ReturnsSpec("int8"))))
        .Should().Contain("public sealed record CountFunction(string CountFunction2)");

    [TestMethod]
    public async Task For_ShouldNumberTheRecordAndTheRow_GivenTwoOverloadsThatReturnTables() =>
        (await CodeOf(new MetadataBuilder()
            .Function("pairs", new[] { new ArgumentSpec("a", "int8") }, new ReturnsSpec("record", Columns: new[] { new ReturnColumnSpec("x", "int8") }), true)
            .Function("pairs", new[] { new ArgumentSpec("b", "int8") }, new ReturnsSpec("record", Columns: new[] { new ReturnColumnSpec("x", "int8") }), true)))
        .Should().Contain("IPostgrestRowsFunction<PairsRow>\n").And.Contain("public sealed record PairsFunction2(long B) : global::Supabase.Postgrest.CallTypedFunction.IPostgrestRowsFunction<PairsRow2>\n");
}
