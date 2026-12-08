using DaniGestao.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Data;

/// <summary>
/// Banco de dados do sistema (EF Core + SQLite).
/// "acesso" (opcional) dá o usuário logado da requisição, para o Registro de alterações saber QUEM fez.
/// Fora de uma requisição (backup automático, Visual Studio, testes) ele fica nulo e o usuário vira "sistema".
/// </summary>
public class PapelariaContext(DbContextOptions<PapelariaContext> options, IHttpContextAccessor? acesso = null) : DbContext(options)
{
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Pedido> Pedidos => Set<Pedido>();
    public DbSet<ItemPedido> ItensPedido => Set<ItemPedido>();
    public DbSet<Pagamento> Pagamentos => Set<Pagamento>();
    public DbSet<Material> Materiais => Set<Material>();
    public DbSet<PedidoMaterial> PedidoMateriais => Set<PedidoMaterial>();
    public DbSet<MovimentacaoEstoque> MovimentacoesEstoque => Set<MovimentacaoEstoque>();
    public DbSet<Produto> Produtos => Set<Produto>();
    public DbSet<AdicionalCatalogo> Adicionais => Set<AdicionalCatalogo>();
    public DbSet<ItemAdicional> ItensAdicionais => Set<ItemAdicional>();
    public DbSet<ArquivoPedido> ArquivosPedido => Set<ArquivoPedido>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<ConfiguracaoPrecificacao> ConfiguracoesPrecificacao => Set<ConfiguracaoPrecificacao>();
    public DbSet<CustoFixo> CustosFixos => Set<CustoFixo>();
    public DbSet<ProdutoMaterial> ProdutoMateriais => Set<ProdutoMaterial>();
    public DbSet<MensagemWhatsApp> Mensagens => Set<MensagemWhatsApp>();
    public DbSet<RegistroAlteracao> RegistrosAlteracao => Set<RegistroAlteracao>();
    public DbSet<ConfiguracaoSistema> ConfiguracoesSistema => Set<ConfiguracaoSistema>();

    // ==========================================================
    // Registro de alterações (quem, quando, o quê)
    // ==========================================================

    /// <summary>Usuário escolhido "na mão" (testes e login). Vazio = o usuário logado na requisição.</summary>
    public string? UsuarioFixo { get; set; }

    /// <summary>Quem está fazendo a alteração agora.</summary>
    public string UsuarioAtual =>
        UsuarioFixo ?? (acesso?.HttpContext?.User.Identity is { IsAuthenticated: true, Name: { Length: > 0 } nome } ? nome : "sistema");

    private int pausas;

    /// <summary>
    /// Desliga o registro automático por um trecho (ex.: a importação da planilha, que registra UMA linha de resumo
    /// em vez de centenas). Uso: using (db.SemRegistro()) { ... }
    /// </summary>
    public IDisposable SemRegistro()
    {
        pausas++;
        return new Religar(this);
    }

    private sealed class Religar(PapelariaContext db) : IDisposable
    {
        private bool feito;
        public void Dispose()
        {
            if (feito) return;
            db.pausas--;
            feito = true;
        }
    }

    /// <summary>Grava uma linha "manual" no registro (login, importação...).</summary>
    public async Task RegistrarAsync(AcaoRegistro acao, string entidade, string descricao, string? detalhe = null,
                                     int? entidadeId = null, int? pedidoId = null, string? usuario = null)
    {
        RegistrosAlteracao.Add(new RegistroAlteracao
        {
            Data = DateTime.Now,
            Usuario = RegistroDeAlteracoes.Cortar(usuario ?? UsuarioAtual, 60)!,
            Acao = acao,
            Entidade = entidade,
            EntidadeId = entidadeId,
            PedidoId = pedidoId,
            Descricao = RegistroDeAlteracoes.Cortar(descricao, 150)!,
            Detalhe = RegistroDeAlteracoes.Cortar(detalhe, 2000)
        });
        using (SemRegistro())
            await SaveChangesAsync();
    }

    /// <summary>
    /// Todo salvamento passa por aqui. Antes de salvar, anota o que mudou (o ChangeTracker ainda tem os valores antigos);
    /// depois de salvar, grava as linhas do registro. As duas gravações ficam numa transação: ou salva tudo, ou nada.
    /// </summary>
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        if (pausas > 0 || !acceptAllChangesOnSuccess) return base.SaveChanges(acceptAllChangesOnSuccess);

        var registro = RegistroDeAlteracoes.Preparar(this, UsuarioAtual);
        if (registro.Vazio) return base.SaveChanges(acceptAllChangesOnSuccess);

        using var transacao = Database.CurrentTransaction is null ? Database.BeginTransaction() : null;
        var resultado = base.SaveChanges(acceptAllChangesOnSuccess);
        var linhas = registro.Concluir();
        foreach (var pedidoId in registro.PedidosExcluidos)
            RegistrosAlteracao.Where(r => r.PedidoId == pedidoId)
                .ExecuteUpdate(r => r.SetProperty(x => x.PedidoId, (int?)null));
        RegistrosAlteracao.AddRange(linhas);
        base.SaveChanges(true);
        transacao?.Commit();
        return resultado;
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        if (pausas > 0 || !acceptAllChangesOnSuccess) return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        var registro = RegistroDeAlteracoes.Preparar(this, UsuarioAtual);
        if (registro.Vazio) return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        await using var transacao = Database.CurrentTransaction is null ? await Database.BeginTransactionAsync(cancellationToken) : null;
        var resultado = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        var linhas = registro.Concluir();
        foreach (var pedidoId in registro.PedidosExcluidos)
            await RegistrosAlteracao.Where(r => r.PedidoId == pedidoId)
                .ExecuteUpdateAsync(r => r.SetProperty(x => x.PedidoId, (int?)null), cancellationToken);
        RegistrosAlteracao.AddRange(linhas);
        await base.SaveChangesAsync(true, cancellationToken);
        if (transacao is not null) await transacao.CommitAsync(cancellationToken);
        return resultado;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Cliente 1 ── N Pedido. Não deixa excluir cliente que tem pedidos.
        modelBuilder.Entity<Pedido>()
            .HasOne(p => p.Cliente)
            .WithMany(c => c.Pedidos)
            .HasForeignKey(p => p.ClienteId)
            .OnDelete(DeleteBehavior.Restrict);

        // Pedido 1 ── N ItemPedido. Excluir o pedido exclui os itens.
        modelBuilder.Entity<ItemPedido>()
            .HasOne(i => i.Pedido)
            .WithMany(p => p.Itens)
            .HasForeignKey(i => i.PedidoId)
            .OnDelete(DeleteBehavior.Cascade);

        // Pedido 1 ── N Pagamento. Excluir o pedido exclui os pagamentos.
        modelBuilder.Entity<Pagamento>()
            .HasOne(p => p.Pedido)
            .WithMany(p => p.Pagamentos)
            .HasForeignKey(p => p.PedidoId)
            .OnDelete(DeleteBehavior.Cascade);

        // Pedido 1 ── N PedidoMaterial N ── 1 Material (materiais usados em cada pedido).
        // Excluir o pedido apaga a lista; um material que está em pedidos não pode ser excluído.
        modelBuilder.Entity<PedidoMaterial>().ToTable("PedidoMateriais");
        modelBuilder.Entity<PedidoMaterial>()
            .HasOne(pm => pm.Pedido)
            .WithMany(p => p.Materiais)
            .HasForeignKey(pm => pm.PedidoId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<PedidoMaterial>()
            .HasOne(pm => pm.Material)
            .WithMany()
            .HasForeignKey(pm => pm.MaterialId)
            .OnDelete(DeleteBehavior.Restrict);

        // Material 1 ── N MovimentacaoEstoque (histórico). Excluir o material apaga o histórico dele.
        modelBuilder.Entity<MovimentacaoEstoque>().ToTable("MovimentacoesEstoque");
        modelBuilder.Entity<MovimentacaoEstoque>()
            .HasOne(m => m.Material)
            .WithMany()
            .HasForeignKey(m => m.MaterialId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<MovimentacaoEstoque>().Property(m => m.Tipo).HasConversion<string>().HasMaxLength(20);
        modelBuilder.Entity<MovimentacaoEstoque>().HasIndex(m => m.Data);

        // Catálogo (produtos e adicionais) — sem vínculo com os pedidos: o item guarda uma cópia do nome e do preço
        modelBuilder.Entity<Produto>().ToTable("Produtos");
        modelBuilder.Entity<AdicionalCatalogo>().ToTable("Adicionais");

        // Produto 1 ── N ProdutoMaterial N ── 1 Material (ficha de custo do produto).
        // Excluir o produto apaga a ficha; um material que está em alguma ficha não pode ser excluído.
        modelBuilder.Entity<ProdutoMaterial>().ToTable("ProdutoMateriais");
        modelBuilder.Entity<ProdutoMaterial>()
            .HasOne(pm => pm.Produto)
            .WithMany(p => p.Materiais)
            .HasForeignKey(pm => pm.ProdutoId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ProdutoMaterial>()
            .HasOne(pm => pm.Material)
            .WithMany()
            .HasForeignKey(pm => pm.MaterialId)
            .OnDelete(DeleteBehavior.Restrict);

        // Precificação: configuração (uma linha) e custos fixos
        modelBuilder.Entity<ConfiguracaoPrecificacao>().ToTable("ConfiguracoesPrecificacao");
        modelBuilder.Entity<CustoFixo>().ToTable("CustosFixos");

        // Mensagens prontas do WhatsApp (uma por chave)
        modelBuilder.Entity<MensagemWhatsApp>().ToTable("MensagensWhatsApp");
        modelBuilder.Entity<MensagemWhatsApp>().HasIndex(m => m.Chave).IsUnique();

        // ItemPedido 1 ── N ItemAdicional (excluir o item apaga os adicionais)
        modelBuilder.Entity<ItemAdicional>().ToTable("ItensAdicionais");
        modelBuilder.Entity<ItemAdicional>()
            .HasOne(a => a.ItemPedido)
            .WithMany(i => i.Adicionais)
            .HasForeignKey(a => a.ItemPedidoId)
            .OnDelete(DeleteBehavior.Cascade);

        // Pedido 1 ── N ArquivoPedido (fotos da arte)
        modelBuilder.Entity<ArquivoPedido>().ToTable("ArquivosPedido");
        modelBuilder.Entity<ArquivoPedido>()
            .HasOne(a => a.Pedido)
            .WithMany(p => p.Arquivos)
            .HasForeignKey(a => a.PedidoId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ArquivoPedido>().Property(a => a.Tipo).HasConversion<string>().HasMaxLength(20);

        // Enums guardados como texto ("EmProducao", "Retirada"...) para ficar legível no banco
        modelBuilder.Entity<Pedido>().Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
        modelBuilder.Entity<Pedido>().Property(p => p.FormaEntrega).HasConversion<string>().HasMaxLength(20);
        modelBuilder.Entity<Pedido>().Property(p => p.CondicaoPagamento).HasConversion<string>().HasMaxLength(20);
        modelBuilder.Entity<Pagamento>().Property(p => p.Forma).HasConversion<string>().HasMaxLength(20);
        modelBuilder.Entity<Material>().Property(m => m.TipoMedida).HasConversion<string>().HasMaxLength(20);

        modelBuilder.Entity<Pedido>().HasIndex(p => p.DataEntrega);
        modelBuilder.Entity<Cliente>().HasIndex(c => c.Nome);
        modelBuilder.Entity<Usuario>().HasIndex(u => u.Login).IsUnique();

        // Configurações do sistema (tela "Configurações"): uma linha só
        modelBuilder.Entity<ConfiguracaoSistema>().ToTable("ConfiguracoesSistema");

        // Registro de alterações (auditoria): sem vínculo (FK) com as outras tabelas,
        // para a linha continuar existindo mesmo depois que o pedido/cliente for excluído
        modelBuilder.Entity<RegistroAlteracao>().ToTable("RegistrosAlteracao");
        modelBuilder.Entity<RegistroAlteracao>().Property(r => r.Acao).HasConversion<string>().HasMaxLength(20);
        modelBuilder.Entity<RegistroAlteracao>().HasIndex(r => r.Data);
        modelBuilder.Entity<RegistroAlteracao>().HasIndex(r => r.PedidoId);
    }
}
