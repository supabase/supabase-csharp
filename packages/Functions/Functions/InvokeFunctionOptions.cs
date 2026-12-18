using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json.Serialization;
using Supabase.Core.Attributes;

namespace Supabase.Functions;

public partial class Client
{
    /// <summary>
    /// The body, headers, method, region and timeout of a function invocation.
    /// An Authorization entry in <see cref="Headers"/> is replaced by a token passed to the call or set with
    /// <see cref="SetAuth"/>.
    /// </summary>
    public class InvokeFunctionOptions
    {
        /// <summary>
        /// Headers sent with the request. They take precedence over the ones <see cref="GetHeaders"/> returns.
        /// </summary>
        public Dictionary<string, string> Headers { get; set; } =
            new Dictionary<string, string>();

        /// <summary>
        /// The values serialized as the JSON body of the request.
        /// </summary>
        [JsonPropertyName("body")]
        public Dictionary<string, object> Body { get; set; } = new Dictionary<string, object>();

        /// <summary>
        /// How long the invocation may take before it is cancelled with a <see cref="System.Threading.Tasks.TaskCanceledException"/>.
        /// Defaults to 100 seconds. A supplied <see cref="ClientOptions.HttpClient"/> still applies its own timeout.
        /// </summary>
        [ImplementedCapability("functions.invocation.timeout", "Per-invoke HttpTimeout, linked with the caller's CancellationToken.")]
        public TimeSpan HttpTimeout { get; set; } = TimeSpan.FromSeconds(100);

        /// <summary>
        /// The HTTP method of the request. Defaults to POST.
        /// </summary>
        [ImplementedCapability("functions.invocation.method_override", "InvokeFunctionOptions.HttpMethod is wired into the request (default POST). [feature-parity.md called this POST-only; the source disagrees as of 2026-06-29.]")]
        public HttpMethod HttpMethod { get; set; } = HttpMethod.Post;

        /// <summary>
        /// The region this invocation runs in. Null uses the region the client was created with.
        /// </summary>
        [ImplementedCapability("functions.invocation.region_selection", "Full AWS region list; per-call override or client default; emits x-region.")]
        public FunctionRegion? FunctionRegion { get; set; } = null;
    }

    /// <summary>
    /// The region a function invocation runs in, sent as the <c>x-region</c> header.
    /// </summary>
    [ImplementedCapability("functions.invocation.region_selection", "Full AWS region list; per-call override or client default; emits x-region.")]
    public class FunctionRegion : IEquatable<FunctionRegion>
    {
        private readonly string region;

        /// <summary>
        /// No region preference. The <c>x-region</c> header is not sent.
        /// </summary>
        public static FunctionRegion Any { get; } = new FunctionRegion("any");

        /// <summary>
        /// Represents the region "ap-northeast-1" for function requests.
        /// </summary>
        public static FunctionRegion ApNortheast1 { get; } =
            new FunctionRegion("ap-northeast-1");

        /// <summary>
        /// Represents the "ap-northeast-2" region for function invocation.
        /// </summary>
        public static FunctionRegion ApNortheast2 { get; } =
            new FunctionRegion("ap-northeast-2");

        /// <summary>
        /// Represents the "ap-south-1" region used for requests.
        /// </summary>
        public static FunctionRegion ApSouth1 { get; } = new FunctionRegion("ap-south-1");

        /// <summary>
        /// Represents the region "ap-southeast-1" for function invocation.
        /// </summary>
        public static FunctionRegion ApSoutheast1 { get; } =
            new FunctionRegion("ap-southeast-1");

        /// <summary>
        /// Represents the "ap-southeast-2" region for requests.
        /// </summary>
        public static FunctionRegion ApSoutheast2 { get; } =
            new FunctionRegion("ap-southeast-2");

        /// <summary>
        /// Represents the Canada (Central) region for requests.
        /// </summary>
        public static FunctionRegion CaCentral1 { get; } = new FunctionRegion("ca-central-1");

        /// <summary>
        /// Represents the "eu-central-1" region for function invocation.
        /// </summary>
        public static FunctionRegion EuCentral1 { get; } = new FunctionRegion("eu-central-1");

        /// <summary>
        /// Represents the "eu-west-1" function region for requests.
        /// </summary>
        public static FunctionRegion EuWest1 { get; } = new FunctionRegion("eu-west-1");

        /// <summary>
        /// Represents the "eu-west-2" region for function invocation requests.
        /// </summary>
        public static FunctionRegion EuWest2 { get; } = new FunctionRegion("eu-west-2");

        /// <summary>
        /// Represents the AWS region 'eu-west-3'.
        /// </summary>
        public static FunctionRegion EuWest3 { get; } = new FunctionRegion("eu-west-3");

        /// <summary>
        /// Represents the South America (São Paulo) region for requests.
        /// </summary>
        public static FunctionRegion SaEast1 { get; } = new FunctionRegion("sa-east-1");

        /// <summary>
        /// Represents the "us-east-1" region for function requests.
        /// </summary>
        public static FunctionRegion UsEast1 { get; } = new FunctionRegion("us-east-1");

        /// <summary>
        /// Represents the us-west-1 region for function requests.
        /// </summary>
        public static FunctionRegion UsWest1 { get; } = new FunctionRegion("us-west-1");

        /// <summary>
        /// Represents the "us-west-2" region for requests.
        /// </summary>
        public static FunctionRegion UsWest2 { get; } = new FunctionRegion("us-west-2");

        /// <summary>
        /// Creates a region from its name, for a region this class has no property for.
        /// </summary>
        /// <param name="region">The region name, such as <c>us-east-1</c>.</param>
        public FunctionRegion(string region) => this.region = region;

        /// <summary>
        /// Checks whether <paramref name="obj"/> is a <see cref="FunctionRegion"/> with the same name.
        /// </summary>
        /// <param name="obj">The object to compare with.</param>
        /// <returns>True when <paramref name="obj"/> is a region with the same name.</returns>
        public override bool Equals(object obj) => obj is FunctionRegion r && this.Equals(r);

        /// <summary>
        /// Returns a hash code computed from the region name.
        /// </summary>
        /// <returns>The hash code of the region name.</returns>
        public override int GetHashCode() => this.region.GetHashCode();

        /// <summary>
        /// Checks whether <paramref name="other"/> has the same region name.
        /// </summary>
        /// <param name="other">The region to compare with.</param>
        /// <returns>True when both regions have the same name.</returns>
        public bool Equals(FunctionRegion other) => this.region == other.region;

        /// <summary>
        /// Checks whether two regions have the same name.
        /// </summary>
        /// <param name="left">The first region.</param>
        /// <param name="right">The second region.</param>
        /// <returns>True when both are null or both have the same name.</returns>
        public static bool operator ==(FunctionRegion? left, FunctionRegion? right) =>
            Equals(left, right);

        /// <summary>
        /// Checks whether two regions have different names.
        /// </summary>
        /// <param name="left">The first region.</param>
        /// <param name="right">The second region.</param>
        /// <returns>True when exactly one is null or their names differ.</returns>
        public static bool operator !=(FunctionRegion? left, FunctionRegion? right) =>
            !Equals(left, right);

        /// <summary>
        /// Converts a region to its name.
        /// </summary>
        /// <param name="region">The region to convert.</param>
        /// <returns>The region name, such as <c>us-east-1</c>.</returns>
        public static explicit operator string(FunctionRegion region) => region.ToString();

        /// <summary>
        /// Converts a region name to a region.
        /// </summary>
        /// <param name="region">The region name, such as <c>us-east-1</c>.</param>
        /// <returns>A region with that name.</returns>
        public static explicit operator FunctionRegion(string region) =>
            new FunctionRegion(region);

        /// <summary>
        /// Returns the region name.
        /// </summary>
        /// <returns>The region name, such as <c>us-east-1</c>, or <c>any</c> for <see cref="Any"/>.</returns>
        public override string ToString() => this.region;
    }
}
