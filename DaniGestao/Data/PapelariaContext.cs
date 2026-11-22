using DaniGestao.Models;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Data;

public class PapelariaContext(DbContextOptions<PapelariaContext> options) : DbContext(options)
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
    }
}
