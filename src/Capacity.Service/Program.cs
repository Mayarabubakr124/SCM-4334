using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateBuilder(args);

var port = int.Parse(Environment.GetEnvironmentVariable("GRPC_PORT") ?? "8081");
builder.WebHost.ConfigureKestrel(o =>
    o.ListenAnyIP(port, l => l.Protocols = HttpProtocols.Http2));

builder.Services.AddGrpc();
builder.Services.AddSingleton<CapacityState>();

var app = builder.Build();
app.MapGrpcService<CapacityGrpcService>();
app.Run();
