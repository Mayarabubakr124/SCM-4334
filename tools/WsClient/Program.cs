using System.Net.WebSockets;
using System.Text;

var courseId = args.Length > 0 ? args[0] : "4334-R1";
var token = Environment.GetEnvironmentVariable("WS_TOKEN")?.Trim();
if (string.IsNullOrEmpty(token))
{
    Console.Error.WriteLine("WS_TOKEN is not set");
    return 1;
}

using var socket = new ClientWebSocket();
socket.Options.SetRequestHeader("Authorization", $"Bearer {token}");
await socket.ConnectAsync(new Uri("ws://localhost:8080/ws"), CancellationToken.None);

var subscribe = $$"""{"action":"subscribe","courseId":"{{courseId}}"}""";
await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(subscribe)),
    WebSocketMessageType.Text, true, CancellationToken.None);

var buffer = new byte[4096];
while (socket.State == WebSocketState.Open)
{
    var received = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
    if (received.MessageType == WebSocketMessageType.Close) break;
    Console.WriteLine(Encoding.UTF8.GetString(buffer, 0, received.Count));
}
return 0;
