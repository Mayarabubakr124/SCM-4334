using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text.Json;

public record SubscribeMessage(string? Action, string? CourseId);

public class EnrolmentEvents
{
    private sealed class Client
    {
        public required WebSocket Socket { get; init; }
        public string? CourseId { get; set; }
        public SemaphoreSlim SendLock { get; } = new(1, 1);
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly ConcurrentDictionary<Guid, Client> _clients = new();

    public async Task HandleAsync(WebSocket socket, CancellationToken token)
    {
        var id = Guid.NewGuid();
        var client = new Client { Socket = socket };
        _clients[id] = client;
        var buffer = new byte[4096];
        try
        {
            while (socket.State == WebSocketState.Open)
            {
                var received = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                if (received.MessageType == WebSocketMessageType.Close) break;

                var message = Parse(buffer.AsSpan(0, received.Count));
                if (message?.Action == "subscribe" && !string.IsNullOrWhiteSpace(message.CourseId))
                {
                    client.CourseId = message.CourseId;
                    await SendAsync(client, new { type = "subscribed", courseId = message.CourseId });
                }
                else
                {
                    await SendAsync(client, new { type = "error", message = "Send action=subscribe and a courseId" });
                }
            }
            if (socket.State == WebSocketState.CloseReceived)
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
        }
        catch (WebSocketException) { }
        catch (OperationCanceledException) { }
        finally { _clients.TryRemove(id, out _); }
    }

    public async Task PublishAsync(string type, EnrolmentResult result)
    {
        var e = result.Enrolment;
        var payload = new
        {
            type,
            enrolmentId = e.Id,
            teamId = e.TeamId,
            courseId = e.CourseId,
            seats = e.Seats,
            status = e.Status.ToString(),
            remaining = result.Remaining,
            timestamp = DateTime.UtcNow
        };
        var targets = _clients.Values.Where(c =>
            string.Equals(c.CourseId, e.CourseId, StringComparison.OrdinalIgnoreCase));
        await Task.WhenAll(targets.Select(c => SendAsync(c, payload)));
    }

    private static SubscribeMessage? Parse(ReadOnlySpan<byte> data)
    {
        try { return JsonSerializer.Deserialize<SubscribeMessage>(data, Json); }
        catch (JsonException) { return null; }
    }

    private static async Task SendAsync(Client client, object payload)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload, Json);
        await client.SendLock.WaitAsync();
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await client.Socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, timeout.Token);
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException) { }
        finally { client.SendLock.Release(); }
    }
}

public static class EnrolmentSocketExtensions
{
    public static void MapEnrolmentSocket(this WebApplication app)
    {
        app.UseWebSockets();
        app.Map("/ws", async (HttpContext context, EnrolmentEvents events) =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = 400;
                return;
            }
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            await events.HandleAsync(socket, context.RequestAborted);
        }).RequireAuthorization();
    }
}
