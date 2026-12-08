using System.Security.Cryptography;
using System.Text;

namespace DaniGestao.Servicos;

/// <summary>
/// Protege o arquivo de backup com senha (criptografia AES-256-GCM).
///
/// Como funciona:
///  1. A senha vira uma chave de 256 bits com PBKDF2 (SHA-256, 200 mil repetições e um "sal" aleatório).
///     As repetições deixam cada tentativa lenta, o que atrapalha quem tentar adivinhar a senha.
///  2. O .zip do backup é cifrado com AES-GCM. O GCM também gera uma "etiqueta" (tag): se a senha estiver
///     errada ou o arquivo tiver sido alterado, a etiqueta não confere e nada é aberto.
///
/// Formato do arquivo (.dgbackup):  "DGBK1" | sal (16) | nonce (12) | tag (16) | conteúdo cifrado
/// </summary>
public static class CriptografiaBackup
{
    public const string Extensao = ".dgbackup";

    private static readonly byte[] Assinatura = "DGBK1"u8.ToArray();
    private const int Iteracoes = 200_000;
    private const int TamanhoSal = 16;
    private const int TamanhoNonce = 12;
    private const int TamanhoTag = 16;
    private const int TamanhoChave = 32; // 256 bits

    /// <summary>True se o arquivo é um backup protegido (olha a assinatura no começo, não a extensão).</summary>
    public static bool EstaProtegido(string caminho)
    {
        var inicio = new byte[Assinatura.Length];
        using var arquivo = File.OpenRead(caminho);
        return arquivo.Read(inicio, 0, inicio.Length) == inicio.Length && inicio.AsSpan().SequenceEqual(Assinatura);
    }

    /// <summary>Cifra o arquivo "origem" (o .zip) com a senha e grava em "destino".</summary>
    public static void Proteger(string origem, string destino, string senha)
    {
        var conteudo = File.ReadAllBytes(origem);
        var sal = RandomNumberGenerator.GetBytes(TamanhoSal);
        var nonce = RandomNumberGenerator.GetBytes(TamanhoNonce); // número usado uma vez só: novo a cada backup
        var cifrado = new byte[conteudo.Length];
        var tag = new byte[TamanhoTag];

        using (var aes = new AesGcm(Chave(senha, sal), TamanhoTag))
            aes.Encrypt(nonce, conteudo, cifrado, tag, associatedData: Assinatura);

        using var saida = File.Create(destino);
        saida.Write(Assinatura);
        saida.Write(sal);
        saida.Write(nonce);
        saida.Write(tag);
        saida.Write(cifrado);
    }

    /// <summary>
    /// Decifra o backup protegido "origem" e grava o .zip em "destino".
    /// Senha errada (ou arquivo alterado): lança SenhaDoBackupIncorretaException e não grava nada.
    /// </summary>
    public static void Abrir(string origem, string destino, string senha)
    {
        var dados = File.ReadAllBytes(origem);
        var cabecalho = Assinatura.Length + TamanhoSal + TamanhoNonce + TamanhoTag;
        if (dados.Length < cabecalho || !dados.AsSpan(0, Assinatura.Length).SequenceEqual(Assinatura))
            throw new InvalidOperationException("este arquivo não é um backup protegido do sistema.");

        var posicao = Assinatura.Length;
        var sal = dados.AsSpan(posicao, TamanhoSal); posicao += TamanhoSal;
        var nonce = dados.AsSpan(posicao, TamanhoNonce); posicao += TamanhoNonce;
        var tag = dados.AsSpan(posicao, TamanhoTag); posicao += TamanhoTag;
        var cifrado = dados.AsSpan(posicao);
        var conteudo = new byte[cifrado.Length];

        try
        {
            using var aes = new AesGcm(Chave(senha, sal.ToArray()), TamanhoTag);
            aes.Decrypt(nonce, cifrado, tag, conteudo, associatedData: Assinatura);
        }
        catch (CryptographicException)
        {
            throw new SenhaDoBackupIncorretaException();
        }

        File.WriteAllBytes(destino, conteudo);
    }

    private static byte[] Chave(string senha, byte[] sal) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(senha), sal, Iteracoes, HashAlgorithmName.SHA256, TamanhoChave);
}

/// <summary>A senha informada não abre o backup.</summary>
public class SenhaDoBackupIncorretaException() : Exception("a senha do backup está incorreta.");
