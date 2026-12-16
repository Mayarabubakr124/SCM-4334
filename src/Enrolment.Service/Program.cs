using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(AssignmentConfig.Load());
builder.Services.AddSingleton<ICapacityGateway, GrpcCapacityGateway>();
builder.Services.AddSingleton<EnrolmentService>();
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "Enrolment API",
        Version = "v1",
        Description = "Training enrolments for assignment 4334. Seats are reserved in the capacity service over gRPC."
    });
    var xml = Path.Combine(AppContext.BaseDirectory, "Enrolment.Service.xml");
    if (File.Exists(xml)) c.IncludeXmlComments(xml);
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.Use(async (context, next) =>
{
    try { await next(); }
    catch (AppException ex)
    {
        context.Response.StatusCode = ex.StatusCode;
        await context.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
});

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapControllers();

app.Run();

public partial class Program { }
