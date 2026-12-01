using BackendAwSmartstay.API.Accommodations.Application.Internal.Services;
using BackendAwSmartstay.API.Accommodations.Interfaces.REST.Transform;
using FluentAssertions;
using SmartStay.Contracts.Http;

namespace SmartStay.Accommodations.Tests;

public class RoomExplorationValidatorTests
{
    private static RoomVrSceneResponse Scene()
    {
        var layout = new RoomLayoutDto(4, 5, 2.7, "Wood", "#F5F0E8",
            [new("OnePlaza", 2, 2, 90)], [], new("S", .4, .9));
        return RoomVrSceneAssembler.ToVrScene(101, layout, RoomLayoutValidator.Validate(layout));
    }

    [Fact]
    public void Validates_a_connected_photo_tour_and_preserves_its_contract()
    {
        var config = new RoomExplorationConfiguration(null, null, "entry",
            [new("entry", "/tours/room-101/entry.jpg", "Entrada", [new("rest", .2, 0)]),
             new("rest", "/tours/room-101/rest.jpg", "Descanso", [new("entry", Math.PI, 0)])]);

        RoomExplorationValidator.Validate(Scene(), config, _ => true).Should().BeEmpty();
        var saved = RoomExplorationValidator.Deserialize(RoomExplorationValidator.Serialize(config));
        saved.Should().BeEquivalentTo(config);
    }

    [Fact]
    public void Rejects_escapes_missing_assets_invalid_angles_overlap_and_unreachable_returns()
    {
        var config = new RoomExplorationConfiguration(new(2, 1.6, 0, 0),
            new("https://example.invalid/model.glb", new(1, 0, 1, 0)), "entry",
            [new("entry", "/tours/../entry.jpg", "Entrada", [new("rest", 5, 0)]),
             new("rest", "/tours/rest.jpg", "Descanso", [])]);
        var errors = RoomExplorationValidator.Validate(Scene(), config, _ => false);
        errors.Should().HaveCount(5);

        var noReturn = config with { Spawn = null, Model = null, Nodes =
            [new("entry", null, "Entrada", [new("rest", 0, 0)], new(-1, 1.6, 1, 0)),
             new("rest", null, "Descanso", [], new(1.5, 1.6, 1, 0))] };
        RoomExplorationValidator.Validate(Scene(), noReturn, _ => true)
            .Should().ContainSingle(error => error.Contains("ida y vuelta"));

        var bed = Scene().Beds.Single();
        RoomExplorationValidator.Validate(Scene(), new(new(bed.X, 1.6, bed.Z, 0), null, null, []), _ => true)
            .Should().ContainSingle(error => error.Contains("camas"));
    }
}
