using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Quizalu.Server.Abstractions;

namespace Quizalu.Server.Infrastructure;

public class TokenService : ITokenService
{
    private readonly string _secretKey;
    private readonly TimeSpan _tokenExpiration;
    public TokenService(string secretKey, TimeSpan tokenExpiration)
    {
        _secretKey = secretKey;
        _tokenExpiration = tokenExpiration;
    }

    public string GenerateToken(ProviderAuthResult authResult,string[] roles)
    {
        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(_secretKey);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, authResult.ExternalUserId.ToString()),
            new(ClaimTypes.Email, authResult.Email ?? string.Empty),
            new(ClaimTypes.Name, authResult.Name ?? string.Empty)
        };
        if (roles != null)
        {
            foreach (var role in roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }
        }

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.Add(_tokenExpiration),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(key), 
                SecurityAlgorithms.HmacSha256Signature
            )
        };

        var token = tokenHandler.CreateToken(tokenDescriptor);
        return tokenHandler.WriteToken(token);
    }
}