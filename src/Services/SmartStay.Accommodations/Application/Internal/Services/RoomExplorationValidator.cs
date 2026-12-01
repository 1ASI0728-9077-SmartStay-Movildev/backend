using System.Text.Json;
using System.Text.RegularExpressions;
using SmartStay.Contracts.Http;

namespace BackendAwSmartstay.API.Accommodations.Application.Internal.Services;

public static class RoomExplorationValidator
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static RoomExplorationConfiguration? Deserialize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : JsonSerializer.Deserialize<RoomExplorationConfiguration>(value, Json);

    public static string? Serialize(RoomExplorationConfiguration? value) =>
        value is null ? null : JsonSerializer.Serialize(value, Json);

    public static bool IsAssetPath(string? path, string extensions) =>
        path is not null && path.Length <= 400 &&
        Regex.IsMatch(path, @"\A/tours/(?:[a-zA-Z0-9_-]+/)*[a-zA-Z0-9_-]+\.(?:" + extensions + @")\z", RegexOptions.IgnoreCase);

    public static IReadOnlyList<string> Validate(RoomVrSceneResponse scene, RoomExplorationConfiguration? config,
        Func<string, bool> exists)
    {
        var errors = new List<string>();
        if (config is null) return errors;

        if (config.Spawn is { } spawn && !Inside(scene, spawn, avoidBeds: true))
            errors.Add("El punto inicial debe estar dentro de la habitación y libre de camas.");
        if (config.Model is { } model &&
            (!Inside(scene, model.Placement, avoidBeds: false) || model.Scale is < .01 or > 10 ||
             !double.IsFinite(model.Scale) || !IsAssetPath(model.Path, "glb") || !exists(model.Path)))
            errors.Add("El modelo debe ser un GLB disponible en /tours, con posición y escala válidas.");

        var nodes = config.Nodes ?? [];
        if (nodes.Count == 0)
        {
            if (!string.IsNullOrEmpty(config.StartNodeId)) errors.Add("El punto inicial requiere al menos una escena.");
            return errors;
        }
        if (nodes.Count > 20 || nodes.Any(node => node is null))
            return [..errors, "Se admiten entre 1 y 20 escenas válidas."];

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var photographic = nodes[0].Panorama is not null;
        foreach (var node in nodes)
        {
            if (node.Id is null || !Regex.IsMatch(node.Id, @"\A[a-z0-9][a-z0-9_-]{0,39}\z") || !ids.Add(node.Id))
                errors.Add("Cada escena requiere un ID único de hasta 40 caracteres (a-z, 0-9, - o _).");
            if (string.IsNullOrWhiteSpace(node.Name) || node.Name.Length > 100)
                errors.Add("Cada escena requiere un nombre de hasta 100 caracteres.");
            if ((node.Panorama is not null) != photographic)
                errors.Add("Un recorrido configurado debe usar un solo tipo de escena.");
            if (node.Panorama is { } photo && (!IsAssetPath(photo, "jpg|jpeg|png|webp") || !exists(photo)))
                errors.Add($"La imagen de {node.Id} debe existir bajo /tours.");
            if ((!photographic && node.Viewpoint is null) ||
                (node.Viewpoint is { } view && !Inside(scene, view, avoidBeds: true)))
                errors.Add($"El punto de vista de {node.Id} debe estar dentro de la habitación y libre de camas.");
        }
        if (config.StartNodeId is null || !ids.Contains(config.StartNodeId))
            errors.Add("La escena inicial debe existir.");

        foreach (var node in nodes)
        {
            if (node.Links is null || node.Links.Count > 19)
            {
                errors.Add($"La escena {node.Id} admite hasta 19 conexiones.");
                continue;
            }
            var targets = new HashSet<string>();
            foreach (var link in node.Links)
            {
                if (link?.NodeId is not { } target || !ids.Contains(target) || target == node.Id || !targets.Add(target) ||
                    !double.IsFinite(link.Yaw) || !double.IsFinite(link.Pitch) ||
                    Math.Abs(link.Yaw) > Math.PI || Math.Abs(link.Pitch) > Math.PI / 2)
                    errors.Add($"Conexión inválida en {node.Id}. Usa otra escena existente y ángulos en radianes.");
            }
        }
        if (errors.Count != 0) return errors;

        var byId = nodes.ToDictionary(n => n.Id);
        // Every scene must be reachable from the entry and have a path back to it.
        var reverse = nodes.ToDictionary(n => n.Id, _ => new List<string>());
        foreach (var node in nodes)
            foreach (var link in node.Links) reverse[link.NodeId].Add(node.Id);
        if (Reachable(config.StartNodeId!, id => byId[id].Links.Select(link => link.NodeId)) != nodes.Count ||
            Reachable(config.StartNodeId!, id => reverse[id]) != nodes.Count)
            errors.Add("Todas las escenas deben tener una ruta de ida y vuelta con la escena inicial.");
        return errors;
    }

    private static int Reachable(string first, Func<string, IEnumerable<string>> neighbors)
    {
        var seen = new HashSet<string>();
        var pending = new Stack<string>();
        pending.Push(first);
        while (pending.TryPop(out var id))
            if (seen.Add(id))
                foreach (var neighbor in neighbors(id)) pending.Push(neighbor);
        return seen.Count;
    }

    private static bool Inside(RoomVrSceneResponse scene, RoomVrSpawn point, bool avoidBeds)
    {
        const double margin = .2;
        if (point is null || !double.IsFinite(point.X) || !double.IsFinite(point.Y) ||
            !double.IsFinite(point.Z) || !double.IsFinite(point.YawDeg) || Math.Abs(point.YawDeg) > 180 ||
            Math.Abs(point.X) > scene.Room.WidthM / 2 - margin ||
            Math.Abs(point.Z) > scene.Room.LengthM / 2 - margin ||
            point.Y < (avoidBeds ? margin : 0) || point.Y > scene.Room.HeightM - margin) return false;
        return !avoidBeds || scene.Beds.All(bed =>
        {
            var theta = bed.RotationDeg * Math.PI / 180;
            var x = point.X - bed.X;
            var z = point.Z - bed.Z;
            return Math.Abs(Math.Cos(theta) * x - Math.Sin(theta) * z) > bed.WidthM / 2 + margin ||
                   Math.Abs(Math.Sin(theta) * x + Math.Cos(theta) * z) > bed.LengthM / 2 + margin;
        });
    }
}
