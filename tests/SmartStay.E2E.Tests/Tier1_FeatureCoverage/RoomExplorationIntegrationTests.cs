using System.Net.Http.Headers;
using SmartStay.Contracts.Http;
using SmartStay.E2E.Tests.Infrastructure.Configuration;
using SmartStay.E2E.Tests.Infrastructure.Fixtures;

namespace SmartStay.E2E.Tests.Tier1_FeatureCoverage;

public class RoomExplorationIntegrationTests
{
    [Fact]
    public async Task Persists_layout_and_tour_enforces_scope_and_preserves_public_contracts()
    {
        var gateway = new Uri(E2ETestConfig.GatewayUrl);
        gateway.IsLoopback.Should().BeTrue("this test edits and restores a seeded room on a local test database");
        using var client = new HttpClient { BaseAddress = gateway };
        var auth = new AuthTokenFixture();
        var admin = await auth.GetAdminTokenAsync(client);
        var guest = await auth.GetGuest1TokenAsync(client);
        const string path = "/api/v1/rooms/101/exploration";

        using (var anonymous = await client.GetAsync(path))
            anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", guest);
        using (var forbidden = await client.GetAsync(path))
            forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admin);
        using (var otherHotel = await client.GetAsync("/api/v1/rooms/201/exploration"))
            otherHotel.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var before = (await client.GetFromJsonAsync<RoomExplorationView>(path))!;
        var layout = before.Layout!;
        var nodes = new TourNode[]
        {
            new("entry", "/tours/room-102/entry.jpg", "Entrada de prueba", [new("window", .3, 0)]),
            new("window", "/tours/room-102/window.jpg", "Ventana de prueba", [new("entry", -1, 0)])
        };
        var config = new RoomExplorationConfiguration(null, null, "window", nodes);
        var payload = new UpdateRoomExplorationRequest(before.Revision, layout, config);

        using (var crossHotel = await client.PutAsJsonAsync("/api/v1/rooms/201/layout", layout))
            crossHotel.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using (var invalid = await client.PostAsJsonAsync(path + "/preview", payload with
        {
            Configuration = config with { StartNodeId = "missing" }
        }))
            invalid.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using (var preview = await client.PostAsJsonAsync(path + "/preview", payload))
        {
            preview.EnsureSuccessStatusCode();
            (await preview.Content.ReadFromJsonAsync<RoomExplorationView>())!.Revision.Should().Be(before.Revision);
        }
        (await client.GetFromJsonAsync<RoomExplorationView>(path))!.Configuration
            .Should().BeEquivalentTo(before.Configuration);

        using var saved = await client.PutAsJsonAsync(path, payload);
        saved.EnsureSuccessStatusCode();
        var updated = (await saved.Content.ReadFromJsonAsync<RoomExplorationView>())!;
        try
        {
            updated.Revision.Should().Be(before.Revision + 1);
            (await client.GetFromJsonAsync<RoomExplorationView>(path))!.Configuration.Should().BeEquivalentTo(config);

            using var publicClient = new HttpClient { BaseAddress = gateway };
            var tour = (await publicClient.GetFromJsonAsync<RoomTourManifest>("/api/v1/rooms/101/tour"))!;
            tour.Source.Should().Be("configured-images");
            tour.StartNodeId.Should().Be("window");
            tour.Nodes.Should().BeEquivalentTo(nodes);
            (await publicClient.GetFromJsonAsync<RoomVrSceneResponse>("/api/v1/rooms/101/vr"))!.RoomId.Should().Be(101);
            using var stale = await client.PutAsJsonAsync(path, payload);
            stale.StatusCode.Should().Be(HttpStatusCode.Conflict);
        }
        finally
        {
            using var restore = await client.PutAsJsonAsync(path,
                new UpdateRoomExplorationRequest(updated.Revision, layout, before.Configuration));
            restore.EnsureSuccessStatusCode();
        }
    }
}
