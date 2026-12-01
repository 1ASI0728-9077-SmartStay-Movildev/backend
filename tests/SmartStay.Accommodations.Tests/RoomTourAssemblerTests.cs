using BackendAwSmartstay.API.Accommodations.Domain.Model.Aggregates;
using BackendAwSmartstay.API.Accommodations.Interfaces.REST.Transform;
using FluentAssertions;

namespace SmartStay.Accommodations.Tests;

public class RoomTourAssemblerTests
{
    [Fact]
    public void Generates_distinct_connected_viewpoints_from_the_room_layout()
    {
        var room = new Room();
        room.SetLayout("""
            {
              "widthM": 4, "lengthM": 5, "heightM": 2.8, "floor": "Wood",
              "wallColor": "#F3E9D7",
              "beds": [{"type":"OnePlaza","x":2,"z":2.5,"rotationDeg":90}],
              "windows": [{"wall":"N","offset":1,"width":1.2}],
              "door": {"wall":"S","offset":1.5,"width":0.9}
            }
            """);
        var scene = RoomVrSceneAssembler.ToVrScene(room);

        var tour = RoomTourAssembler.FromScene(scene);

        tour.Source.Should().Be("rendered-layout");
        tour.StartNodeId.Should().Be("entry");
        tour.Nodes.Select(n => n.Id).Should().Contain(["entry", "rest", "window"]);
        tour.Nodes.Select(n => (n.Viewpoint!.X, n.Viewpoint.Z)).Should().OnlyHaveUniqueItems();
        foreach (var node in tour.Nodes)
        {
            node.Panorama.Should().BeNull();
            Math.Abs(node.Viewpoint!.X).Should().BeLessThan(scene.Room.WidthM / 2);
            Math.Abs(node.Viewpoint.Z).Should().BeLessThan(scene.Room.LengthM / 2);
            node.Links.Select(link => link.NodeId).Should().BeEquivalentTo(
                tour.Nodes.Where(other => other.Id != node.Id).Select(other => other.Id));
        }
    }
}
