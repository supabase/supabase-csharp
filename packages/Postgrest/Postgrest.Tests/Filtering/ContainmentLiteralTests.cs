using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest;
using Supabase.Postgrest.Interfaces;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.Filtering;

/// <summary>
///     Containment and overlap filters given a literal string against a live PostgREST: Postgres reads the
///     literal as a value of the column's type, so circle, tsrange, int4range and array columns can be filtered
///     with the typed operators.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class ContainmentLiteralTests
{
    private const string Center = "<(0,0),2>";
    private const string FarAway = "<(10,10),1>";
    private const string Morning = "[2024-01-01 08:00, 2024-01-01 12:00)";
    private const string Evening = "[2024-01-01 17:00, 2024-01-01 22:00)";

    private readonly string label = Guid.NewGuid().ToString();

    private IPostgrestTable<DeliveryZone> Zones() =>
        LocalStack.Client().Table<DeliveryZone>().Filter("label", Operator.Equals, this.label);

    private async Task SeedZones() =>
        await LocalStack.Client().Table<DeliveryZone>().Insert(new List<DeliveryZone>
        {
            new() { Label = this.label, Area = Center, OpenHours = Morning },
            new() { Label = this.label, Area = FarAway, OpenHours = Evening }
        });

    private static async Task<List<User>> AllUsers() => (await LocalStack.Client().Table<User>().Get()).Models;

    private async Task<IEnumerable<string>> AreasOf(IPostgrestTable<DeliveryZone> query) =>
        (await query.Get()).Models.Select(zone => zone.Area);

    [TestMethod]
    public async Task FilterContains_ShouldSelectZonesCoveringThePoint_GivenACircleLiteral()
    {
        await this.SeedZones();
        (await this.AreasOf(this.Zones().Filter("area", Operator.Contains, "<(1,1),0>"))).Should().Equal(Center);
    }

    [TestMethod]
    public async Task FilterContainedIn_ShouldSelectZonesInsideTheCircle_GivenACircleLiteral()
    {
        await this.SeedZones();
        (await this.AreasOf(this.Zones().Filter("area", Operator.ContainedIn, "<(0,0),5>"))).Should().Equal(Center);
    }

    [TestMethod]
    public async Task FilterOverlap_ShouldSelectZonesIntersectingTheCircle_GivenACircleLiteral()
    {
        await this.SeedZones();
        (await this.AreasOf(this.Zones().Filter("area", Operator.Overlap, "<(11,10),1>"))).Should().Equal(FarAway);
    }

    [TestMethod]
    public async Task FilterContains_ShouldSelectZonesOpenForTheWholeSlot_GivenATsrangeLiteral()
    {
        await this.SeedZones();
        (await this.AreasOf(this.Zones().Filter(zone => zone.OpenHours!, Operator.Contains,
            "[2024-01-01 09:00, 2024-01-01 10:00)"))).Should().Equal(Center);
    }

    [TestMethod]
    public async Task FilterOverlap_ShouldSelectZonesOpenDuringPartOfTheSlot_GivenATsrangeLiteral()
    {
        await this.SeedZones();
        (await this.AreasOf(this.Zones().Filter("open_hours", Operator.Overlap,
            "[2024-01-01 21:00, 2024-01-01 23:00)"))).Should().Equal(FarAway);
    }

    [TestMethod]
    public async Task Not_ShouldExcludeZonesCoveringThePoint_GivenACircleLiteral()
    {
        await this.SeedZones();
        (await this.AreasOf(this.Zones().Not("area", Operator.Contains, "<(1,1),0>"))).Should().Equal(FarAway);
    }

    [TestMethod]
    public async Task Or_ShouldSelectZonesMatchingEitherLiteral_GivenLiteralsWithReservedCharacters()
    {
        await this.SeedZones();
        (await this.AreasOf(this.Zones().Or(new List<IPostgrestQueryFilter>
        {
            new QueryFilter("area", Operator.Contains, "<(1,1),0>"),
            new QueryFilter("open_hours", Operator.Overlap, "[2024-01-01 21:00, 2024-01-01 23:00)")
        }))).Should().BeEquivalentTo(new[] { Center, FarAway });
    }

    [TestMethod]
    public async Task FilterContains_ShouldSelectRowsWhoseRangeContainsTheSpan_GivenAnExclusiveBoundLiteral()
    {
        var inclusive = await LocalStack.Client().Table<User>().Filter("age_range", Operator.Contains, new IntRange(20, 29)).Get();
        var filtered = await LocalStack.Client().Table<User>().Filter("age_range", Operator.Contains, "[20,30)").Get();
        filtered.Models.Should().NotBeEmpty().And.Equal(inclusive.Models);
    }

    [TestMethod]
    public async Task FilterContains_ShouldSelectRowsHoldingEveryElement_GivenAnArrayLiteral()
    {
        var filtered = await LocalStack.Client().Table<User>().Filter("favorite_numbers", Operator.Contains, "{1,2}").Get();
        filtered.Models.Should().Equal((await AllUsers())
            .Where(m => m.FavoriteNumbers is { } numbers && numbers.Contains(1) && numbers.Contains(2)).ToList());
    }
}
