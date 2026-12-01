using SmartStay.Contracts.Http;

namespace BackendAwSmartstay.API.Accommodations.Interfaces.REST.Transform;

public static class RoomTourAssembler
{
    public static RoomTourManifest FromScene(RoomVrSceneResponse scene)
    {
        var halfWidth = scene.Room.WidthM / 2;
        var halfLength = scene.Room.LengthM / 2;
        var points = new List<(string Id, string Name, RoomVrSpawn Spawn)>();
        var eyeHeight = Math.Min(scene.Spawn.Y, scene.Room.HeightM - .15);

        bool IsClear(double x, double z)
        {
            if (Math.Abs(x) > halfWidth - .2 || Math.Abs(z) > halfLength - .2)
                return false;

            return scene.Beds.All(bed =>
            {
                var radians = bed.RotationDeg * Math.PI / 180;
                var dx = x - bed.X;
                var dz = z - bed.Z;
                var localX = Math.Cos(radians) * dx - Math.Sin(radians) * dz;
                var localZ = Math.Sin(radians) * dx + Math.Cos(radians) * dz;
                return Math.Abs(localX) > bed.WidthM / 2 + .2 || Math.Abs(localZ) > bed.LengthM / 2 + .2;
            });
        }

        var grid = Enumerable.Range(0, 13).SelectMany(ix => Enumerable.Range(0, 13)
            .Select(iz => ((ix / 12d - .5) * scene.Room.WidthM, (iz / 12d - .5) * scene.Room.LengthM)))
            .Where(point => IsClear(point.Item1, point.Item2)).ToArray();

        void Add(string id, string name, double x, double z, double lookX, double lookZ)
        {
            var nearest = grid
                .Prepend((x, z))
                .Where(p => IsClear(p.Item1, p.Item2) && points.All(existing =>
                    DistanceSquared(existing.Spawn.X, existing.Spawn.Z, p.Item1, p.Item2) > .36))
                .OrderBy(p => DistanceSquared(x, z, p.Item1, p.Item2))
                .Select(p => ((double X, double Z)?)p).FirstOrDefault();
            if (nearest is not { } position) return;
            var yaw = Heading(position.X, position.Z, lookX, lookZ);
            points.Add((id, name, new RoomVrSpawn(position.X, eyeHeight, position.Z, yaw * 180 / Math.PI)));
        }

        Add("entry", "Entrada", scene.Spawn.X, scene.Spawn.Z, 0, 0);
        var bed = scene.Beds.FirstOrDefault();
        if (bed is not null)
            Add("rest", "Zona de descanso", bed.X - bed.WidthM * .8, bed.Z + bed.LengthM * .35, bed.X, bed.Z);
        foreach (var wall in scene.Walls)
        {
            var window = wall.Openings.FirstOrDefault(opening => opening.Kind == "window");
            if (window is null) continue;
            var dx = wall.End.X - wall.Start.X;
            var dz = wall.End.Z - wall.Start.Z;
            var wallLength = Math.Sqrt(dx * dx + dz * dz);
            if (wallLength <= 0) continue;
            var fraction = (window.OffsetM + window.WidthM / 2) / wallLength;
            var x = wall.Start.X + dx * fraction;
            var z = wall.Start.Z + dz * fraction;
            Add("window", "Ventana", x * .65, z * .65, x, z);
            break;
        }
        Add("overview", "Vista interior", 0, 0, bed?.X ?? 0, bed?.Z ?? 0);
        if (points.Count == 0)
            points.Add(("entry", "Entrada", scene.Spawn with { Y = eyeHeight }));

        var nodes = points.Select(point => new TourNode(point.Id, null, point.Name,
            points.Where(other => other.Id != point.Id)
                .Select(other => new TourLink(other.Id, Heading(point.Spawn.X, point.Spawn.Z, other.Spawn.X, other.Spawn.Z), 0))
                .ToArray(),
            point.Spawn)).ToArray();
        return new RoomTourManifest(scene.RoomId, nodes[0].Id, nodes, "rendered-layout");
    }

    private static double Heading(double x, double z, double toX, double toZ) =>
        Math.Atan2(x - toX, z - toZ);

    private static double DistanceSquared(double x, double z, double toX, double toZ) =>
        (x - toX) * (x - toX) + (z - toZ) * (z - toZ);
}
