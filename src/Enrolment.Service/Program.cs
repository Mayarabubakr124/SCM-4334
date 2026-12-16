using CoreWCF;
using CoreWCF.Configuration;
using CoreWCF.Description;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

var signingKey = Environment.GetEnvironmentVariable("JWT_SIGNING_KEY");
if (string.IsNullOrWhiteSpace(signingKey) || signingKey.Length < 32)
    throw new InvalidOperationException("JWT_SIGNING_KEY must be set and at least 32 characters long");

builder.Services.AddSingleton(AssignmentConfig.Load());
builder.Services.AddSingleton<ICapacityGateway, GrpcCapacityGateway>();
builder.Services.AddSingleton<EnrolmentService>();
builder.Services.AddSingleton<EnrolmentEvents>();
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            ValidateIssuer = true,
            ValidIssuer = "scm-4334-issuer",
            ValidateAudience = true,
            ValidAudience = "scm-4334-api",
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            RoleClaimType = "role",
            NameClaimType = "sub"
        };
    });

builder.Services.AddAuthorization(o =>
    o.AddPolicy("AdminOnly", p => p.RequireAssertion(c => c.User.IsInRole("admin") || c.User.HasClaim("role", "admin"))));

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

builder.Services.AddServiceModelServices();
builder.Services.AddServiceModelMetadata();
builder.Services.AddTransient<AvailabilityService>();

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

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapEnrolmentSocket();
app.MapControllers();

app.UseServiceModel(s =>
{
    s.AddService<AvailabilityService>(o => o.BaseAddresses.Add(new Uri("http://localhost/")));
    s.AddServiceEndpoint<AvailabilityService, IAvailabilityService>(new BasicHttpBinding(), "/soap/availability");
});
app.Services.GetRequiredService<ServiceMetadataBehavior>().HttpGetEnabled = true;

app.Run();

public partial class Program { }
