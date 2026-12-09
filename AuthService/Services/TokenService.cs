using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
namespace AuthService.Services;

public class TokenService
{
    private const string Key = "KEY_KEY_KEY_KEY_KEY123456789_abcdefg_KEY";

    public string GenerateToken(string username)
    {
        var claims = new[]
        {
        new Claim(ClaimTypes.Name, username),
        new Claim("userId", username)
    };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: "auth",
            audience: "api",
            expires: DateTime.UtcNow.AddMinutes(15),
            claims: claims,
          
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}