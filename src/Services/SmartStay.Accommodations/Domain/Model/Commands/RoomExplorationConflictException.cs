namespace BackendAwSmartstay.API.Accommodations.Domain.Model.Commands;

public sealed class RoomExplorationConflictException(Exception? inner = null)
    : Exception("The room changed after the exploration configuration was loaded.", inner);
