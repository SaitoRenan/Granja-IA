using System.Security.Cryptography;
using Granja.Api.Banco;
using Granja.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Granja.Api.Services;

/// <summary>A senha nunca é guardada: só o hash dela, que não dá para desfazer.</summary>
public sealed class ServicoDeUsuarios(
    GranjaContexto banco, IConfiguration configuracao, IHostEnvironment ambiente, ILogger<ServicoDeUsuarios> log)
{
    private const string Dono = "dono";
    private const string SenhaDeDemonstracao = "granja-demo";

    private static readonly PasswordHasher<Usuario> Hasher = new();
    private static readonly Usuario Ninguem = new() { SenhaHash = Hasher.HashPassword(new(), Guid.NewGuid().ToString()) };

    public async Task<Usuario?> ConferirAsync(string nome, string senha, CancellationToken ct)
    {
        var arrumado = nome.Trim().ToLowerInvariant();
        var usuario = await banco.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Nome == arrumado, ct);

        // Confere uma senha mesmo quando o usuário não existe, para a demora não entregar quem tem conta.
        return Confere(usuario ?? Ninguem, senha) ? usuario : null;
    }

    /// <summary>
    /// A senha do dono vem de <c>Dono:Senha</c>. Sem ela, em desenvolvimento é a de demonstração, e fora de
    /// desenvolvimento o servidor sorteia uma e escreve no log uma vez só, quando cria.
    /// </summary>
    public async Task GarantirDonoAsync(CancellationToken ct = default)
    {
        var dono = await banco.Usuarios.SingleOrDefaultAsync(u => u.Nome == Dono, ct);
        var configurada = configuracao["Dono:Senha"];
        if (string.IsNullOrWhiteSpace(configurada)) configurada = ambiente.IsDevelopment() ? SenhaDeDemonstracao : null;

        string senha;
        if (configurada is not null)
        {
            if (dono is not null && Confere(dono, configurada)) return;
            senha = configurada;
        }
        else
        {
            // O banco pode ter vindo de desenvolvimento, com a senha que está escrita na documentação. Essa não serve aqui.
            if (dono is not null && !Confere(dono, SenhaDeDemonstracao)) return;
            senha = RandomNumberGenerator.GetString("abcdefghijkmnpqrstuvwxyz23456789", 16);
            log.LogWarning("Senha do usuário \"{Usuario}\", sorteada agora e mostrada só desta vez: {Senha}", Dono, senha);
        }

        if (dono is null) banco.Usuarios.Add(dono = new() { Nome = Dono, Papel = Dono });
        dono.SenhaHash = Hasher.HashPassword(dono, senha);
        await banco.SaveChangesAsync(ct);
    }

    private static bool Confere(Usuario usuario, string senha) =>
        Hasher.VerifyHashedPassword(usuario, usuario.SenhaHash, senha) != PasswordVerificationResult.Failed;
}
