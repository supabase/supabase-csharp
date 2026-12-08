using System;
using System.Runtime.Serialization;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Postgrest;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Converters;

namespace Postgrest.Tests.Serialization;

/// <summary>
///     An enum whose member is marked <see cref="UnknownLabelAttribute" />: a label the enum doesn't list reads as
///     that member, and writing that member is refused, since it stands for no label.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class UnknownLabelTests
{
    [JsonConverter(typeof(PostgrestStringEnumConverter))]
    public enum Genre
    {
        [EnumMember(Value = "sci-fi")] SciFi,
        [EnumMember(Value = "fantasy")] Fantasy,
        [UnknownLabel] Unknown
    }

    public enum Shelf
    {
        Top,
        [UnknownLabel] Unknown
    }

    public enum Plain
    {
        First,
        Second
    }

    private static readonly JsonSerializerOptions Settings = Client.SerializerSettings(new ClientOptions());

    [TestMethod]
    public void Read_ShouldReadTheUnknownMember_GivenALabelTheEnumDoesNotList() =>
        JsonSerializer.Deserialize<Genre>("\"horror\"", Settings).Should().Be(Genre.Unknown);

    [TestMethod]
    public void Read_ShouldReadTheListedMember_GivenAListedLabel() =>
        JsonSerializer.Deserialize<Genre>("\"fantasy\"", Settings).Should().Be(Genre.Fantasy);

    [TestMethod]
    public void Read_ShouldReadTheDefault_GivenALabelAnEnumWithoutUnknownMemberDoesNotList() =>
        JsonSerializer.Deserialize<Plain>("\"Third\"", Settings).Should().Be(Plain.First, "an enum that marks no member keeps reading the default");

    [TestMethod]
    public void Read_ShouldReadTheDefault_GivenNull() =>
        JsonSerializer.Deserialize<Genre>("null", Settings).Should().Be(Genre.SciFi, "null stands for no label rather than a label the enum doesn't list");

    [TestMethod]
    public void Read_ShouldReadTheMemberByName_GivenTheNameOfAMemberInAnotherCase() =>
        JsonSerializer.Deserialize<Genre>("\"scifi\"", Settings).Should().Be(Genre.SciFi, "a member's name is read too, ignoring case");

    [TestMethod]
    public void Write_ShouldWriteTheLabel_GivenAListedMember() =>
        JsonSerializer.Serialize(Genre.SciFi, Settings).Should().Be("\"sci-fi\"");

    [TestMethod]
    public void Write_ShouldThrow_GivenTheUnknownMember() =>
        FluentActions.Invoking(() => JsonSerializer.Serialize(Genre.Unknown, Settings))
            .Should().Throw<ArgumentException>().WithMessage("*Genre.Unknown*");

    [TestMethod]
    public void Write_ShouldThrow_GivenTheUnknownMemberOfAnEnumWrittenAsANumber() =>
        FluentActions.Invoking(() => JsonSerializer.Serialize(Shelf.Unknown, Settings))
            .Should().Throw<ArgumentException>().WithMessage("*Shelf.Unknown*");

    [TestMethod]
    public void Write_ShouldWriteTheNumber_GivenAnotherMemberOfAnEnumWrittenAsANumber() =>
        JsonSerializer.Serialize(Shelf.Top, Settings).Should().Be("0");
}
