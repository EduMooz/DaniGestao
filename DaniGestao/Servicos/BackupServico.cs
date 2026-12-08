using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DaniGestao.Data;
using Microsoft.Data.Sqlite;

namespace DaniGestao.Servicos;

/// <summary>
/// Configuração do backup. Fica no arquivo "backup.json", ao lado do banco
/// (fora do banco de propósito: restaurar um backup antigo não muda a pasta escolhida).
/// </summary>
public class ConfiguracaoBackup
{
    public string? Pasta { get; set; }
    public DateTime? UltimoBackup { get; set; }
    public string? UltimoArquivo { get; set; }
    public string? UltimoErro { get; set; }
    public DateTime? UltimoErroEm { get; set; }

    /// <summary>
    /// Senha do backup, guardada cifrada pelo Windows (DPAPI): só o usuário do Windows deste computador consegue ler.
    /// Assim o backup automático usa a senha sem perguntar, e quem copiar o backup.json para outro computador não consegue lê-la.
    /// </summary>
    public string? SenhaProtegida { get; set; }

    /// <summary>True quando os backups novos são protegidos com senha.</summary>
    [JsonIgnore]
    public bool Protegido => !string.IsNullOrEmpty(SenhaProtegida);

    /// <summary>True quando a última tentativa falhou (e não houve backup com sucesso depois).</summary>
    [JsonIgnore]
    public bool UltimaTentativaFalhou => UltimoErro is not null && (UltimoBackup is null || UltimoErroEm > UltimoBackup);
}

/// <summary>Um arquivo .zip de backup na pasta escolhida.</summary>
public record ArquivoBackup(string Nome, string Caminho, DateTime Data, long Tamanho)
{
    public string TamanhoTexto => Tamanho >= 1024 * 1024
        ? $"{Tamanho / 1024d / 1024d:0.0} MB"
        : $"{Math.Max(1, Tamanho / 1024)} KB";

    public bool AntesDeRestaurar => Nome.Contains("antes-de-restaurar", StringComparison.OrdinalIgnoreCase);

    /// <summary>Backup protegido com senha (.dgbackup).</summary>
    public bool Protegido => Nome.EndsWith(CriptografiaBackup.Extensao, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Pasta sugerida na tela (OneDrive, Google Drive, pendrive, Documentos).</summary>
public record SugestaoPasta(string Nome, string Icone, string Caminho);

/// <summary>
/// Backup do sistema: um .zip com o banco de dados e as fotos dos pedidos, salvo numa pasta.
/// Se a pasta estiver dentro do OneDrive ou do Google Drive, o aplicativo deles envia para a nuvem sozinho.
/// </summary>
public class BackupServico
{
    // Vêm da tela "Configurações" (o ConfiguracoesServico preenche ao abrir o programa e ao salvar)
    public static int QuantidadeGuardada { get; set; } = Models.ConfiguracaoSistema.PadraoBackupsGuardados;
    public static int DiasParaAviso { get; set; } = Models.ConfiguracaoSistema.PadraoDiasAvisoBackup;
    private const string NomeBanco = "dani-gestao.db";
    private const string Prefixo = "backup-";
    private const string SubPasta = "DaniGestao-Backups";

    private readonly SemaphoreSlim trava = new(1, 1);   // um backup/restauração por vez
    private readonly object travaConfig = new();
    private readonly string connectionString;
    private readonly string pastaSistema;
    private readonly string arquivoConfig;
    private readonly IServiceScopeFactory scopes;
    private readonly ILogger<BackupServico> log;
    private readonly MensagensWhatsApp mensagens;

    public BackupServico(IConfiguration config, IWebHostEnvironment env, IServiceScopeFactory scopes, ILogger<BackupServico> log,
                         MensagensWhatsApp mensagens)
    {
        this.mensagens = mensagens;
        connectionString = config.GetConnectionString("Papelaria") ?? $"Data Source={NomeBanco}";
        pastaSistema = env.ContentRootPath;
        arquivoConfig = Path.Combine(pastaSistema, "backup.json");
        this.scopes = scopes;
        this.log = log;
    }

    /// <summary>Pasta usada quando nenhuma foi escolhida: Documentos\DaniGestao-Backups.</summary>
    public static string PastaPadrao =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), SubPasta);

    public string PastaAtual => LerConfiguracao().Pasta is { Length: > 0 } pasta ? pasta : PastaPadrao;

    // ------------------------------------------------------------------ configuração

    public ConfiguracaoBackup LerConfiguracao()
    {
        lock (travaConfig)
        {
            try
            {
                if (File.Exists(arquivoConfig))
                    return JsonSerializer.Deserialize<ConfiguracaoBackup>(File.ReadAllText(arquivoConfig)) ?? new();
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Não foi possível ler {Arquivo}", arquivoConfig);
            }
            return new();
        }
    }

    private void Alterar(Action<ConfiguracaoBackup> mudanca)
    {
        lock (travaConfig)
        {
            var cfg = LerConfiguracao();
            mudanca(cfg);
            File.WriteAllText(arquivoConfig, JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true }));
        }
    }

    /// <summary>Salva a pasta escolhida. Vazio = volta para a pasta padrão. Retorna a mensagem de erro, ou null se deu certo.</summary>
    public string? DefinirPasta(string? pasta)
    {
        pasta = pasta?.Trim().Trim('"').Trim();
        if (string.IsNullOrEmpty(pasta))
        {
            Alterar(c => { c.Pasta = null; c.UltimoErro = null; c.UltimoErroEm = null; });
            return null;
        }

        if (!Path.IsPathFullyQualified(pasta))
            return @"Informe o caminho completo da pasta (ex.: C:\Users\Dani\OneDrive\DaniGestao-Backups).";

        try
        {
            pasta = Path.GetFullPath(pasta);
            if (pasta.StartsWith(Path.GetFullPath(pastaSistema), StringComparison.OrdinalIgnoreCase))
                return "Escolha uma pasta fora da pasta do sistema (se o computador estragar, o backup vai junto).";

            // Confere se dá para criar e gravar na pasta
            Directory.CreateDirectory(pasta);
            var teste = Path.Combine(pasta, $".teste-{Guid.NewGuid():N}.tmp");
            File.WriteAllText(teste, "ok");
            File.Delete(teste);
        }
        catch (Exception ex)
        {
            return $"Não foi possível usar essa pasta: {ex.Message}";
        }

        Alterar(c => { c.Pasta = pasta; c.UltimoErro = null; c.UltimoErroEm = null; });
        return null;
    }

    // ------------------------------------------------------------------ senha do backup

    public const int TamanhoMinimoSenha = RegraSenha.TamanhoMinimo;

    // "Tempero" extra da proteção do Windows: só este sistema usa este valor
    private static readonly byte[] EntropiaDpapi = "DaniGestao-senha-do-backup"u8.ToArray();

    /// <summary>Liga a proteção com senha (ou troca a senha). Retorna a mensagem de erro, ou null se deu certo.</summary>
    public string? DefinirSenha(string? senha, string? confirmacao)
    {
        // Mesma regra da senha do login: 8+ caracteres, com letra, número e caractere especial
        if (RegraSenha.Validar(senha) is { } erro)
            return erro.Replace("A senha precisa", "A senha do backup precisa");
        if (senha != confirmacao)
            return "As senhas não são iguais.";

        var protegida = ProtectedData.Protect(Encoding.UTF8.GetBytes(senha!), EntropiaDpapi, DataProtectionScope.CurrentUser);
        Alterar(c => c.SenhaProtegida = Convert.ToBase64String(protegida));
        return null;
    }

    /// <summary>Desliga a proteção: os próximos backups voltam a ser .zip comuns (os protegidos continuam com a senha).</summary>
    public void RemoverSenha() => Alterar(c => c.SenhaProtegida = null);

    /// <summary>A senha guardada (decifrada pelo Windows), ou null se não houver ou se o backup.json veio de outro computador.</summary>
    private string? SenhaGuardada()
    {
        var protegida = LerConfiguracao().SenhaProtegida;
        if (string.IsNullOrEmpty(protegida)) return null;
        try
        {
            var bytes = ProtectedData.Unprotect(Convert.FromBase64String(protegida), EntropiaDpapi, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            log.LogWarning(ex, "A senha do backup guardada não pôde ser lida (backup.json de outro computador ou usuário?)");
            return null;
        }
    }

    /// <summary>Procura OneDrive, Google Drive e pendrives neste computador.</summary>
    public List<SugestaoPasta> Sugestoes()
    {
        var lista = new List<SugestaoPasta>();
        void Adicionar(string nome, string icone, string raiz)
        {
            var caminho = Path.Combine(raiz, SubPasta);
            if (!lista.Any(s => s.Caminho.Equals(caminho, StringComparison.OrdinalIgnoreCase)))
                lista.Add(new SugestaoPasta(nome, icone, caminho));
        }

        try
        {
            // OneDrive: o Windows informa a pasta em variáveis de ambiente
            foreach (var variavel in new[] { "OneDrive", "OneDriveConsumer", "OneDriveCommercial" })
            {
                var raiz = Environment.GetEnvironmentVariable(variavel);
                if (!string.IsNullOrEmpty(raiz) && Directory.Exists(raiz))
                    Adicionar("OneDrive", "bi-cloud", raiz);
            }

            // Google Drive para computador: "G:\Meu Drive" (unidade) ou "C:\Users\...\Google Drive\Meu Drive" (pasta espelhada)
            var perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var raizesGoogle = new List<string> { Path.Combine(perfil, "Google Drive"), perfil };
            foreach (var drive in DriveInfo.GetDrives())
            {
                try
                {
                    if (!drive.IsReady) continue;
                    if (drive.DriveType == DriveType.Removable)
                        Adicionar($"Pendrive ({drive.Name.TrimEnd('\\', '/')})", "bi-usb-drive", drive.RootDirectory.FullName);
                    else
                        raizesGoogle.Add(drive.RootDirectory.FullName);
                }
                catch { /* unidade sem resposta: ignora */ }
            }
            foreach (var raiz in raizesGoogle)
                foreach (var nome in new[] { "Meu Drive", "My Drive" })
                {
                    var pasta = Path.Combine(raiz, nome);
                    if (Directory.Exists(pasta)) Adicionar("Google Drive", "bi-google", pasta);
                }
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Erro ao procurar pastas sugeridas para o backup");
        }

        Adicionar("Documentos (só neste computador)", "bi-folder",
                  Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        return lista;
    }

    // ------------------------------------------------------------------ situação

    /// <summary>Um backup automático por dia.</summary>
    public bool PrecisaBackupAutomatico()
    {
        var ultimo = LerConfiguracao().UltimoBackup;
        return ultimo is null || ultimo.Value.Date < DateTime.Today;
    }

    /// <summary>Texto do aviso do Painel, ou null quando está tudo em dia.</summary>
    public string? Aviso()
    {
        var cfg = LerConfiguracao();
        if (cfg.UltimaTentativaFalhou)
            return $"o último backup não deu certo ({cfg.UltimoErro}).";
        if (cfg.UltimoBackup is null)
            return "ainda não foi feito nenhum backup.";
        var dias = (int)(DateTime.Now - cfg.UltimoBackup.Value).TotalDays;
        return dias > DiasParaAviso ? $"o último backup foi há {dias} dias." : null;
    }

    public List<ArquivoBackup> ListarBackups()
    {
        try
        {
            var pasta = PastaAtual;
            if (!Directory.Exists(pasta)) return [];
            return ArquivosDeBackup(pasta)
                .Select(f => new ArquivoBackup(f.Name, f.FullName, f.LastWriteTime, f.Length))
                .ToList();
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Não foi possível listar os backups");
            return [];
        }
    }

    /// <summary>Caminho de um backup da lista. Só aceita o nome do arquivo (sem pastas), para não abrir outros arquivos do computador.</summary>
    public string? CaminhoDoBackup(string? nome)
    {
        if (string.IsNullOrWhiteSpace(nome) || nome != Path.GetFileName(nome) ||
            !nome.StartsWith(Prefixo, StringComparison.OrdinalIgnoreCase) ||
            !ExtensaoDeBackup(nome))
            return null;
        var caminho = Path.Combine(PastaAtual, nome);
        return File.Exists(caminho) ? caminho : null;
    }

    private static IEnumerable<FileInfo> ArquivosDeBackup(string pasta) =>
        new DirectoryInfo(pasta).GetFiles($"{Prefixo}*")
            .Where(f => ExtensaoDeBackup(f.Name))
            .OrderByDescending(f => f.LastWriteTime);

    /// <summary>.zip (sem senha) ou .dgbackup (protegido com senha).</summary>
    private static bool ExtensaoDeBackup(string nome) =>
        nome.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ||
        nome.EndsWith(CriptografiaBackup.Extensao, StringComparison.OrdinalIgnoreCase);

    // ------------------------------------------------------------------ fazer backup

    /// <summary>Faz um backup agora. Em caso de erro, registra (aparece no Painel) e repassa a exceção.</summary>
    public async Task<ArquivoBackup> FazerBackupAsync(string? sufixo = null, CancellationToken ct = default)
    {
        await trava.WaitAsync(ct);
        try
        {
            return await FazerBackupSemTravaAsync(sufixo, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Falha no backup");
            Alterar(c => { c.UltimoErro = ex.Message; c.UltimoErroEm = DateTime.Now; });
            throw;
        }
        finally
        {
            trava.Release();
        }
    }

    private async Task<ArquivoBackup> FazerBackupSemTravaAsync(string? sufixo, CancellationToken ct)
    {
        var pasta = PastaAtual;
        Directory.CreateDirectory(pasta);

        var agora = DateTime.Now;
        var senha = SenhaGuardada();
        if (LerConfiguracao().Protegido && senha is null)
            throw new InvalidOperationException("a senha do backup não pôde ser lida neste computador. Cadastre a senha de novo na tela de Backup.");
        var extensao = senha is null ? ".zip" : CriptografiaBackup.Extensao;
        var nome = $"{Prefixo}{agora:yyyy-MM-dd_HHmmss}{(sufixo is null ? "" : "-" + sufixo)}{extensao}";
        var destino = Path.Combine(pasta, nome);
        var parcial = destino + ".parcial";
        var pastaTemp = Path.Combine(Path.GetTempPath(), $"DaniGestao-backup-{Guid.NewGuid():N}");
        Directory.CreateDirectory(pastaTemp);

        try
        {
            // 1) Cópia segura do banco: o VACUUM INTO funciona mesmo com o sistema aberto e em uso
            var copiaBanco = Path.Combine(pastaTemp, NomeBanco);
            await using (var conexao = new SqliteConnection(connectionString))
            {
                await conexao.OpenAsync(ct);
                await using var comando = conexao.CreateCommand();
                comando.CommandText = "VACUUM INTO $arquivo";
                comando.Parameters.AddWithValue("$arquivo", copiaBanco);
                await comando.ExecuteNonQueryAsync(ct);
            }

            // 2) Monta o .zip (com nome provisório, para a nuvem não enviar um arquivo pela metade).
            //    Com senha, o .zip é montado na pasta temporária e só o arquivo cifrado vai para a pasta do backup.
            var zipMontado = senha is null ? parcial : Path.Combine(pastaTemp, "backup.zip");
            await Task.Run(() =>
            {
                using var zip = ZipFile.Open(zipMontado, ZipArchiveMode.Create);
                zip.CreateEntryFromFile(copiaBanco, NomeBanco, CompressionLevel.Optimal);

                var pastaArquivos = Path.Combine(pastaSistema, "Arquivos");
                if (Directory.Exists(pastaArquivos))
                {
                    foreach (var arquivo in Directory.EnumerateFiles(pastaArquivos, "*", SearchOption.AllDirectories))
                    {
                        var relativo = Path.GetRelativePath(pastaSistema, arquivo).Replace('\\', '/');
                        zip.CreateEntryFromFile(arquivo, relativo, CompressionLevel.Fastest); // fotos já são comprimidas
                    }
                }

                var leia = zip.CreateEntry("LEIA-backup.txt");
                using var escritor = new StreamWriter(leia.Open(), Encoding.UTF8);
                escritor.WriteLine($"Backup do sistema da Dani feito em {agora:dd/MM/yyyy} às {agora:HH:mm:ss}.");
                escritor.WriteLine("Contém o banco de dados (dani-gestao.db) e as fotos dos pedidos (pasta Arquivos).");
                escritor.WriteLine("Para restaurar: abra o sistema > Backup > Restaurar de um arquivo, e escolha este arquivo.");
            }, ct);

            // 3) Protegido: cifra o .zip com a senha (AES-256)
            if (senha is not null)
                await Task.Run(() => CriptografiaBackup.Proteger(zipMontado, parcial, senha), ct);

            File.Move(parcial, destino, overwrite: true);
        }
        finally
        {
            try { Directory.Delete(pastaTemp, true); } catch { /* temporário */ }
            try { if (File.Exists(parcial)) File.Delete(parcial); } catch { /* temporário */ }
        }

        ApagarAntigos(pasta);
        Alterar(c => { c.UltimoBackup = agora; c.UltimoArquivo = nome; c.UltimoErro = null; c.UltimoErroEm = null; });
        return new ArquivoBackup(nome, destino, agora, new FileInfo(destino).Length);
    }

    /// <summary>Mantém só os últimos backups, para não lotar a nuvem.</summary>
    private void ApagarAntigos(string pasta)
    {
        try
        {
            foreach (var antigo in ArquivosDeBackup(pasta).Skip(QuantidadeGuardada))
            {
                try { antigo.Delete(); } catch { /* em uso: fica para a próxima */ }
            }
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Não foi possível apagar backups antigos");
        }
    }

    // ------------------------------------------------------------------ restaurar

    /// <summary>
    /// Volta o sistema para o estado de um backup (.zip).
    /// Antes de substituir, faz um backup do estado atual ("...-antes-de-restaurar.zip").
    /// </summary>
    /// <param name="arquivo">O backup: .zip comum ou protegido com senha (.dgbackup).</param>
    /// <param name="senhaDigitada">Senha digitada na tela (para backup protegido). Se vazia, tenta a senha guardada neste computador.</param>
    public async Task RestaurarAsync(string arquivo, string? senhaDigitada = null, CancellationToken ct = default)
    {
        await trava.WaitAsync(ct);
        var pastaTemp = Path.Combine(Path.GetTempPath(), $"DaniGestao-restaurar-{Guid.NewGuid():N}");
        var pastaArquivos = Path.Combine(pastaSistema, "Arquivos");
        var pastaNova = Path.Combine(pastaSistema, "Arquivos-restaurando"); // mesmo disco: a troca é instantânea
        var pastaVelha = Path.Combine(pastaSistema, "Arquivos-antigo");

        try
        {
            Directory.CreateDirectory(pastaTemp);
            var bancoTemp = Path.Combine(pastaTemp, NomeBanco);

            // 0) Backup protegido: decifra para um .zip temporário (tenta a senha digitada e depois a guardada)
            var arquivoZip = arquivo;
            if (CriptografiaBackup.EstaProtegido(arquivo))
            {
                arquivoZip = Path.Combine(pastaTemp, "backup-aberto.zip");
                var senhas = new[] { senhaDigitada, SenhaGuardada() }.Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
                if (senhas.Count == 0)
                    throw new InvalidOperationException("este backup é protegido por senha. Digite a senha do backup para restaurar.");

                var abriu = false;
                foreach (var senha in senhas)
                {
                    try
                    {
                        CriptografiaBackup.Abrir(arquivo, arquivoZip, senha!);
                        abriu = true;
                        break;
                    }
                    catch (SenhaDoBackupIncorretaException) { /* tenta a próxima */ }
                }
                if (!abriu)
                    throw new InvalidOperationException(string.IsNullOrEmpty(senhaDigitada)
                        ? "este backup foi protegido com outra senha. Digite a senha que era usada quando ele foi feito."
                        : "a senha do backup está incorreta.");
            }

            // 1) Abre e confere o .zip antes de mexer em qualquer coisa
            using (var zip = ZipFile.OpenRead(arquivoZip))
            {
                var entradaBanco = zip.GetEntry(NomeBanco)
                    ?? throw new InvalidOperationException("este arquivo não é um backup do sistema (não tem o banco de dados).");
                entradaBanco.ExtractToFile(bancoTemp);
                ValidarBanco(bancoTemp);

                if (Directory.Exists(pastaNova)) Directory.Delete(pastaNova, true);
                Directory.CreateDirectory(pastaNova);
                var raizNova = Path.GetFullPath(pastaNova) + Path.DirectorySeparatorChar;
                foreach (var entrada in zip.Entries)
                {
                    if (string.IsNullOrEmpty(entrada.Name) ||
                        !entrada.FullName.StartsWith("Arquivos/", StringComparison.OrdinalIgnoreCase))
                        continue;
                    var destino = Path.GetFullPath(Path.Combine(pastaNova, entrada.FullName["Arquivos/".Length..]));
                    if (!destino.StartsWith(raizNova, StringComparison.OrdinalIgnoreCase)) continue; // caminho suspeito
                    Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
                    entrada.ExtractToFile(destino, overwrite: true);
                }
            }

            // 2) Backup de segurança do estado atual
            await FazerBackupSemTravaAsync("antes-de-restaurar", ct);

            // 3) Banco: copia o banco do backup para dentro do banco em uso (API de backup do SQLite)
            var origemCs = new SqliteConnectionStringBuilder
            {
                DataSource = bancoTemp,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false
            }.ToString();
            await using (var origem = new SqliteConnection(origemCs))
            {
                await using var destino = new SqliteConnection(connectionString);
                await origem.OpenAsync(ct);
                await destino.OpenAsync(ct);
                origem.BackupDatabase(destino);
            }
            SqliteConnection.ClearAllPools();

            // 4) Fotos dos pedidos
            try
            {
                if (Directory.Exists(pastaVelha)) Directory.Delete(pastaVelha, true);
                if (Directory.Exists(pastaArquivos)) Directory.Move(pastaArquivos, pastaVelha);
                Directory.Move(pastaNova, pastaArquivos);
                try { Directory.Delete(pastaVelha, true); } catch { /* sobra: apagada na próxima restauração */ }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"os dados foram restaurados, mas as fotos não puderam ser trocadas ({ex.Message}). Feche o sistema, abra de novo e restaure outra vez.", ex);
            }

            // 5) Um backup antigo pode ser de uma versão anterior: aplica as migrations que faltam
            //    (e "adota" um backup de antes das Migrations, como na abertura do sistema)
            using var scope = scopes.CreateScope();
            AtualizacaoBanco.Preparar(scope.ServiceProvider.GetRequiredService<PapelariaContext>());
            mensagens.Recarregar(); // as mensagens do WhatsApp vêm do banco restaurado
            scope.ServiceProvider.GetRequiredService<ConfiguracoesServico>().Carregar(); // e as configurações também
            Alterar(c => { c.UltimoErro = null; c.UltimoErroEm = null; });
        }
        finally
        {
            try { Directory.Delete(pastaTemp, true); } catch { /* temporário */ }
            try { if (Directory.Exists(pastaNova)) Directory.Delete(pastaNova, true); } catch { /* temporário */ }
            trava.Release();
        }
    }

    /// <summary>Confere se o arquivo é mesmo um banco do sistema (e não está danificado).</summary>
    private static void ValidarBanco(string caminho)
    {
        var cabecalho = new byte[16];
        using (var fs = File.OpenRead(caminho))
        {
            if (fs.Read(cabecalho, 0, cabecalho.Length) < cabecalho.Length ||
                Encoding.ASCII.GetString(cabecalho, 0, 15) != "SQLite format 3")
                throw new InvalidOperationException("o banco de dados dentro do backup está danificado.");
        }

        var cs = new SqliteConnectionStringBuilder { DataSource = caminho, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString();
        using var conexao = new SqliteConnection(cs);
        conexao.Open();
        using var comando = conexao.CreateCommand();
        comando.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('Pedidos', 'Clientes', 'Usuarios')";
        if (Convert.ToInt32(comando.ExecuteScalar()) < 3)
            throw new InvalidOperationException("este arquivo não parece ser um backup do sistema da Dani.");
    }
}

/// <summary>Faz o backup automático: um por dia, logo depois de abrir o sistema ou enquanto ele estiver aberto.</summary>
public class BackupAutomatico(BackupServico backup, ILogger<BackupAutomatico> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); // deixa o sistema terminar de abrir
            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(30));
            do
            {
                if (backup.PrecisaBackupAutomatico())
                {
                    try
                    {
                        await backup.FazerBackupAsync(null, stoppingToken);
                        log.LogInformation("Backup automático feito.");
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        // O erro já ficou registrado (aparece no Painel). Tenta de novo em 30 minutos.
                        log.LogWarning("Backup automático falhou: {Erro}", ex.Message);
                    }
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // sistema fechando
        }
    }
}
