using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using ArqApp.Datos;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ArqApp.Mcp;

public static class TokenMcpHash
{
    /// Token en claro (se muestra una sola vez) y su hash SHA-256 hex (lo único que se guarda).
    public static string Generar(out string hash)
    {
        var token = "arq_" + Base64Url(RandomNumberGenerator.GetBytes(32));
        hash = Hash(token);
        return token;
    }

    public static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string Base64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

/// Esquema Bearer solo para /mcp: busca el hash del token entre los no revocados ni vencidos.
public sealed class TokenMcpHandler(IOptionsMonitor<AuthenticationSchemeOptions> o, ILoggerFactory l, UrlEncoder e,
    AppDbContext db, UserManager<Usuario> um, TimeProvider reloj) : AuthenticationHandler<AuthenticationSchemeOptions>(o, l, e)
{
    public const string Esquema = "TokenMcp";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var h = Request.Headers.Authorization.ToString();
        if (!h.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return AuthenticateResult.NoResult();
        var hash = TokenMcpHash.Hash(h["Bearer ".Length..].Trim());
        var ahora = reloj.GetUtcNow();
        var t = await db.TokensMcp.AsNoTracking().FirstOrDefaultAsync(x => x.Hash == hash && x.RevocadoEn == null && (x.ExpiraEn == null || x.ExpiraEn > ahora));
        if (t is null) return AuthenticateResult.Fail("Token inválido, revocado o vencido.");
        var u = await um.FindByIdAsync(t.UsuarioId.ToString());
        // Bloquear la cuenta corta también el MCP (el sello de seguridad solo invalida la cookie).
        if (u is null || await um.IsLockedOutAsync(u)) return AuthenticateResult.Fail("Token inválido.");

        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, u.Id.ToString()), new(ClaimTypes.Name, u.UserName ?? ""), new("amr", "mcp") };
        claims.AddRange((await um.GetRolesAsync(u)).Select(r => new Claim(ClaimTypes.Role, r)));
        var id = new ClaimsIdentity(claims, Esquema);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(id), Esquema));
    }
}
