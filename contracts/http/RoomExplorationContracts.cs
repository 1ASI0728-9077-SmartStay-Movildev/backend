namespace SmartStay.Contracts.Http;

public sealed record RoomModelAsset(string Path, RoomVrSpawn Placement, double Scale = 1);

public sealed record RoomExplorationConfiguration(
    RoomVrSpawn? Spawn,
    RoomModelAsset? Model,
    string? StartNodeId,
    IReadOnlyList<TourNode>? Nodes);

public sealed record UpdateRoomExplorationRequest(
    int Revision,
    RoomLayoutDto Layout,
    RoomExplorationConfiguration? Configuration);

public sealed record RoomExplorationView(
    int RoomId,
    int Revision,
    RoomLayoutDto? Layout,
    RoomExplorationConfiguration? Configuration,
    RoomVrSceneResponse? Scene,
    RoomTourManifest? Tour);
