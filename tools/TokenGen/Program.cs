using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

var mode = args.Length > 0 ? args[0] : "user";
var keyText = Environment.GetEnvironmentVariable("JWT_SIGNING_KEY");
if (string.IsNullOrWhiteSpace(keyText))
{
    Console.Error.WriteLine("JWT_SIGNING_KEY is not set");
    return 1;
}

var issuer = "scm-4334-issuer";
var audience = "scm-4334-api";
var role = "user";
var subject = "alice";
var now = DateTime.UtcNow;
var notBefore = now.AddMinutes(-1);
var expires = now.AddMinutes(60);

switch (mode)
{
    case "user": break;
    case "admin": role = "admin"; subject = "root"; break;
    case "expired": notBefore = now.AddMinutes(-10); expires = now.AddMinutes(-5); break;
    case "wrongkey": keyText += "-tampered"; break;
    case "wrongaud": audience = "other-api"; break;
    case "wrongissuer": issuer = "other-issuer"; break;
    default:
        Console.Error.WriteLine("Usage: TokenGen user|admin|expired|wrongkey|wrongaud|wrongissuer");
        return 1;
}

var creds = new SigningCredentials(
    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyText)),
    SecurityAlgorithms.HmacSha256);

var token = new JwtSecurityToken(
    issuer: issuer,
    audience: audience,
    claims: new[] { new Claim("sub", subject), new Claim("role", role) },
    notBefore: notBefore,
    expires: expires,
    signingCredentials: creds);

Console.WriteLine(new JwtSecurityTokenHandler().WriteToken(token));
return 0;
