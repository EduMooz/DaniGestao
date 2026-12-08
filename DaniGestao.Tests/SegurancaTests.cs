using System.IO.Compression;
using DaniGestao.Servicos;

namespace DaniGestao.Tests;

/// <summary>Proteção dos dados: backup com senha, senha do login e limite de tentativas.</summary>
public class SegurancaTests
{
    /// <summary>Cria um .zip pequeno numa pasta temporária, como se fosse um backup.</summary>
    private static string ZipDeExemplo(string pasta)
    {
        var caminho = Path.Combine(pasta, "backup.zip");
        using var zip = ZipFile.Open(caminho, ZipArchiveMode.Create);
        using var escritor = new StreamWriter(zip.CreateEntry("dados.txt").Open());
        escritor.Write("Maya Lima — (16) 99218-4614");
        return caminho;
    }

    private static string PastaTemporaria()
    {
        var pasta = Path.Combine(Path.GetTempPath(), $"DaniGestao-teste-{Guid.NewGuid():N}");
        Directory.CreateDirectory(pasta);
        return pasta;
    }

    [Fact]
    public void Backup_protegido_abre_com_a_senha_certa_e_volta_igual()
    {
        var pasta = PastaTemporaria();
        try
        {
            var original = ZipDeExemplo(pasta);
            var protegido = Path.Combine(pasta, "backup" + CriptografiaBackup.Extensao);
            var aberto = Path.Combine(pasta, "aberto.zip");

            CriptografiaBackup.Proteger(original, protegido, "papel roxo 2026");
            CriptografiaBackup.Abrir(protegido, aberto, "papel roxo 2026");

            Assert.True(CriptografiaBackup.EstaProtegido(protegido));
            Assert.False(CriptografiaBackup.EstaProtegido(original));
            Assert.Equal(File.ReadAllBytes(original), File.ReadAllBytes(aberto)); // byte a byte igual
        }
        finally { Directory.Delete(pasta, true); }
    }

    [Fact]
    public void Backup_protegido_nao_mostra_os_dados_das_clientes()
    {
        var pasta = PastaTemporaria();
        try
        {
            var protegido = Path.Combine(pasta, "backup" + CriptografiaBackup.Extensao);
            CriptografiaBackup.Proteger(ZipDeExemplo(pasta), protegido, "papel roxo 2026");

            // Sem a senha, o arquivo nem é um .zip: não dá para abrir no Windows
            Assert.Throws<InvalidDataException>(() => ZipFile.OpenRead(protegido).Dispose());
        }
        finally { Directory.Delete(pasta, true); }
    }

    [Fact]
    public void Senha_errada_nao_abre_o_backup()
    {
        var pasta = PastaTemporaria();
        try
        {
            var protegido = Path.Combine(pasta, "backup" + CriptografiaBackup.Extensao);
            var aberto = Path.Combine(pasta, "aberto.zip");
            CriptografiaBackup.Proteger(ZipDeExemplo(pasta), protegido, "papel roxo 2026");

            Assert.Throws<SenhaDoBackupIncorretaException>(() => CriptografiaBackup.Abrir(protegido, aberto, "senha errada"));
            Assert.False(File.Exists(aberto)); // nada é gravado
        }
        finally { Directory.Delete(pasta, true); }
    }

    [Fact]
    public void Backup_alterado_e_recusado()
    {
        var pasta = PastaTemporaria();
        try
        {
            var protegido = Path.Combine(pasta, "backup" + CriptografiaBackup.Extensao);
            CriptografiaBackup.Proteger(ZipDeExemplo(pasta), protegido, "papel roxo 2026");

            // Muda um byte no meio do conteúdo cifrado: a "etiqueta" do AES-GCM não confere mais
            var bytes = File.ReadAllBytes(protegido);
            bytes[^5] ^= 0xFF;
            File.WriteAllBytes(protegido, bytes);

            Assert.Throws<SenhaDoBackupIncorretaException>(() =>
                CriptografiaBackup.Abrir(protegido, Path.Combine(pasta, "aberto.zip"), "papel roxo 2026"));
        }
        finally { Directory.Delete(pasta, true); }
    }

    [Fact]
    public void Senha_do_login_e_guardada_com_hash_e_sal()
    {
        var hash1 = SenhaHelper.Gerar("papel roxo 2026");
        var hash2 = SenhaHelper.Gerar("papel roxo 2026");

        Assert.DoesNotContain("papel roxo", hash1);              // nunca em texto
        Assert.NotEqual(hash1, hash2);                            // sal aleatório: mesma senha, hash diferente
        Assert.True(SenhaHelper.Verificar("papel roxo 2026", hash1));
        Assert.False(SenhaHelper.Verificar("papel roxo 2025", hash1));
    }

    [Fact]
    public void Cinco_senhas_erradas_bloqueiam_o_login_por_5_minutos()
    {
        var login = $"teste-{Guid.NewGuid():N}"; // login único: não mistura com outros testes
        var agora = new DateTime(2026, 12, 3, 10, 0, 0);

        for (var i = 1; i <= 4; i++)
            Assert.Equal(5 - i, TentativasLogin.RegistrarErro(login, agora));  // restam 4, 3, 2, 1
        Assert.Null(TentativasLogin.Bloqueado(login, agora));                  // ainda não bloqueou

        Assert.Equal(0, TentativasLogin.RegistrarErro(login, agora));          // 5º erro
        Assert.NotNull(TentativasLogin.Bloqueado(login, agora.AddMinutes(4))); // bloqueado
        Assert.Null(TentativasLogin.Bloqueado(login, agora.AddMinutes(6)));    // liberou depois de 5 min
    }

    [Fact]
    public void Login_certo_zera_as_tentativas()
    {
        var login = $"teste-{Guid.NewGuid():N}";
        TentativasLogin.RegistrarErro(login);
        TentativasLogin.RegistrarErro(login);

        TentativasLogin.Limpar(login);

        Assert.Equal(TentativasLogin.MaximoErros - 1, TentativasLogin.RegistrarErro(login)); // recomeçou do zero
    }

    // ---------- Senha forte (login e backup) ----------

    [Theory]
    [InlineData("Papel-roxo-2026!")]
    [InlineData("dani@2026")]
    [InlineData("Atelier#1")]
    public void Senha_com_letra_numero_e_caractere_especial_e_aceita(string senha)
    {
        Assert.Null(RegraSenha.Validar(senha));
    }

    [Theory]
    [InlineData("papelaria123", "caractere especial")]   // a senha inicial antiga: sem símbolo
    [InlineData("papel roxo!", "número")]                 // sem número
    [InlineData("12345678!", "letra")]                    // sem letra
    [InlineData("Ab1!", "8 caracteres")]                  // curta
    [InlineData("", "8 caracteres")]
    public void Senha_fraca_e_recusada_dizendo_o_que_falta(string senha, string falta)
    {
        var erro = RegraSenha.Validar(senha);

        Assert.NotNull(erro);
        Assert.Contains(falta, erro);
    }

    [Fact]
    public void Espaco_nao_conta_como_caractere_especial()
    {
        Assert.False(RegraSenha.EhEspecial(' '));
        Assert.True(RegraSenha.EhEspecial('!'));
        Assert.True(RegraSenha.EhEspecial('-'));
        Assert.False(RegraSenha.EhEspecial('a'));
    }
}
