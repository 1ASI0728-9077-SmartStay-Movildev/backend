using BackendAwSmartstay.API.Accommodations.Application.Internal.Services;
using BackendAwSmartstay.API.Accommodations.Domain.Model.Aggregates;
using SmartStay.Contracts.Http;

namespace BackendAwSmartstay.API.Accommodations.Interfaces.REST.Transform;

internal static class RoomExplorationAssembler
{
    public static RoomExplorationView Read(Room room, Func<string, bool> exists)
    {
        var layout = RoomLayoutValidator.Deserialize(room.Layout);
        var config = RoomExplorationValidator.Deserialize(room.Exploration);
        var validated = layout is null ? null : RoomLayoutValidator.Validate(layout);
        var scene = validated?.IsValid == true ? RoomVrSceneAssembler.ToVrScene(room.Id, layout!, validated, config) : null;
        return Create(room, layout, config, scene, exists);
    }

    public static RoomExplorationView Create(Room room, RoomLayoutDto? layout,
        RoomExplorationConfiguration? config, RoomVrSceneResponse? scene, Func<string, bool> exists)
    {
        var tour = PhotoTour(room, config, exists);
        if (tour is null && scene is not null) tour = RoomTourAssembler.FromScene(scene);
        return new RoomExplorationView(room.Id, room.ExplorationRevision, layout, config, scene, tour);
    }

    private static RoomTourManifest? PhotoTour(Room room, RoomExplorationConfiguration? config, Func<string, bool> exists)
    {
        if (config?.Nodes is { Count: > 0 } nodes)
        {
            if (nodes[0].Panorama is null)
                return new RoomTourManifest(room.Id, config.StartNodeId!, nodes, "rendered-layout");
            return nodes.All(node => node.Panorama is { } p && exists(p))
                ? new RoomTourManifest(room.Id, config.StartNodeId!, nodes, "configured-images") : null;
        }

        var root = room.TourPath?.TrimEnd('/');
        const string manifest = "/manifest.json";
        if (root?.EndsWith(manifest, StringComparison.OrdinalIgnoreCase) == true) root = root[..^manifest.Length];
        if (string.IsNullOrWhiteSpace(root)) return null;
        var entry = root + "/entry.jpg";
        var window = root + "/window.jpg";
        if (root.StartsWith("/tours/", StringComparison.Ordinal) && (!exists(entry) || !exists(window))) return null;
        return new RoomTourManifest(room.Id, "entry",
            [new("entry", entry, "Entrada", [new("window", 0, 0)]),
             new("window", window, "Ventana y Balcón", [new("entry", Math.PI, 0)])]);
    }
}
