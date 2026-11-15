using System.Data;
using DaniGestao.Models;
using DaniGestao.Servicos;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Data;

/// <summary>Cria o usuário inicial e, se configurado, dados fictícios para demonstração.</summary>
public static class DbInicializador
{
    /// <summary>
    /// Acrescenta no banco as colunas criadas em versões novas do sistema, sem apagar os dados.
    /// (O EnsureCreated só cria o banco do zero; ele não altera um banco que já existe.)
    /// </summary>
    public static void AtualizarEsquema(PapelariaContext db)
    {
        AdicionarColunaSeFaltar(db, "Clientes", "Cpf", "TEXT NULL");
        AdicionarColunaSeFaltar(db, "Clientes", "Cep", "TEXT NULL");
        AdicionarColunaSeFaltar(db, "Materiais", "ValorUnitario", "TEXT NOT NULL DEFAULT '0.0'");
        AdicionarColunaSeFaltar(db, "Materiais", "TipoMedida", "TEXT NOT NULL DEFAULT 'Unidade'");
        AdicionarColunaSeFaltar(db, "Pedidos", "EstoqueBaixado", "INTEGER NOT NULL DEFAULT 0");
        AdicionarColunaSeFaltar(db, "Pedidos", "ValorFrete", "TEXT NOT NULL DEFAULT '0.0'");
        AdicionarColunaSeFaltar(db, "Materiais", "ValorFrete", "TEXT NULL");
        AdicionarColunaSeFaltar(db, "Materiais", "FretePorUnidade", "TEXT NOT NULL DEFAULT '0.0'");

        // Tabela nova: materiais usados em cada pedido
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "PedidoMateriais" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_PedidoMateriais" PRIMARY KEY AUTOINCREMENT,
                "PedidoId" INTEGER NOT NULL,
                "MaterialId" INTEGER NOT NULL,
                "Quantidade" REAL NOT NULL,
                CONSTRAINT "FK_PedidoMateriais_Pedidos_PedidoId" FOREIGN KEY ("PedidoId") REFERENCES "Pedidos" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_PedidoMateriais_Materiais_MaterialId" FOREIGN KEY ("MaterialId") REFERENCES "Materiais" ("Id") ON DELETE RESTRICT
            );
            """);
        db.Database.ExecuteSqlRaw("""CREATE INDEX IF NOT EXISTS "IX_PedidoMateriais_PedidoId" ON "PedidoMateriais" ("PedidoId");""");
        db.Database.ExecuteSqlRaw("""CREATE INDEX IF NOT EXISTS "IX_PedidoMateriais_MaterialId" ON "PedidoMateriais" ("MaterialId");""");

        // Tabela nova: histórico de entradas e saídas do estoque
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "MovimentacoesEstoque" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_MovimentacoesEstoque" PRIMARY KEY AUTOINCREMENT,
                "MaterialId" INTEGER NOT NULL,
                "Data" TEXT NOT NULL,
                "Tipo" TEXT NOT NULL,
                "Quantidade" REAL NOT NULL,
                "SaldoDepois" REAL NOT NULL,
                "ValorUnitario" TEXT NOT NULL,
                "PedidoId" INTEGER NULL,
                "Observacao" TEXT NULL,
                CONSTRAINT "FK_MovimentacoesEstoque_Materiais_MaterialId" FOREIGN KEY ("MaterialId") REFERENCES "Materiais" ("Id") ON DELETE CASCADE
            );
            """);
        db.Database.ExecuteSqlRaw("""CREATE INDEX IF NOT EXISTS "IX_MovimentacoesEstoque_MaterialId" ON "MovimentacoesEstoque" ("MaterialId");""");
        db.Database.ExecuteSqlRaw("""CREATE INDEX IF NOT EXISTS "IX_MovimentacoesEstoque_Data" ON "MovimentacoesEstoque" ("Data");""");

        // Tabelas novas: catálogo de produtos e adicionais
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "Produtos" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_Produtos" PRIMARY KEY AUTOINCREMENT,
                "Nome" TEXT NOT NULL,
                "Categoria" TEXT NULL,
                "PrecoPadrao" TEXT NOT NULL,
                "Descricao" TEXT NULL,
                "Ativo" INTEGER NOT NULL
            );
            """);
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "Adicionais" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_Adicionais" PRIMARY KEY AUTOINCREMENT,
                "Nome" TEXT NOT NULL,
                "Valor" TEXT NOT NULL,
                "Ativo" INTEGER NOT NULL
            );
            """);

        // Tabela nova: adicionais de cada item do pedido
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "ItensAdicionais" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_ItensAdicionais" PRIMARY KEY AUTOINCREMENT,
                "ItemPedidoId" INTEGER NOT NULL,
                "Descricao" TEXT NOT NULL,
                "Valor" TEXT NOT NULL,
                CONSTRAINT "FK_ItensAdicionais_ItensPedido_ItemPedidoId" FOREIGN KEY ("ItemPedidoId") REFERENCES "ItensPedido" ("Id") ON DELETE CASCADE
            );
            """);
        db.Database.ExecuteSqlRaw("""CREATE INDEX IF NOT EXISTS "IX_ItensAdicionais_ItemPedidoId" ON "ItensAdicionais" ("ItemPedidoId");""");

        // Tabela nova: fotos/arquivos do pedido
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "ArquivosPedido" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_ArquivosPedido" PRIMARY KEY AUTOINCREMENT,
                "PedidoId" INTEGER NOT NULL,
                "NomeArquivo" TEXT NOT NULL,
                "NomeOriginal" TEXT NOT NULL,
                "ContentType" TEXT NOT NULL,
                "Tamanho" INTEGER NOT NULL,
                "Tipo" TEXT NOT NULL,
                "Descricao" TEXT NULL,
                "EnviadoEm" TEXT NOT NULL,
                CONSTRAINT "FK_ArquivosPedido_Pedidos_PedidoId" FOREIGN KEY ("PedidoId") REFERENCES "Pedidos" ("Id") ON DELETE CASCADE
            );
            """);
        db.Database.ExecuteSqlRaw("""CREATE INDEX IF NOT EXISTS "IX_ArquivosPedido_PedidoId" ON "ArquivosPedido" ("PedidoId");""");
    }

    private static void AdicionarColunaSeFaltar(PapelariaContext db, string tabela, string coluna, string definicao)
    {
        var conexao = db.Database.GetDbConnection();
        var abriuAqui = conexao.State != ConnectionState.Open;
        if (abriuAqui) conexao.Open();
        try
        {
            using var comando = conexao.CreateCommand();
            comando.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{tabela}') WHERE name = '{coluna}'";
            var existe = Convert.ToInt64(comando.ExecuteScalar()) > 0;
            if (!existe)
            {
                comando.CommandText = $"ALTER TABLE \"{tabela}\" ADD COLUMN \"{coluna}\" {definicao}";
                comando.ExecuteNonQuery();
            }
        }
        finally
        {
            if (abriuAqui) conexao.Close();
        }
    }

    public static void Popular(PapelariaContext db, IConfiguration config)
    {
        // Usuário da Dani (só na primeira vez)
        if (!db.Usuarios.Any())
        {
            var admin = config.GetSection("AdminInicial");
            db.Usuarios.Add(new Usuario
            {
                Nome = admin["Nome"] ?? "Dani",
                Login = (admin["Login"] ?? "dani").Trim().ToLowerInvariant(),
                SenhaHash = SenhaHelper.Gerar(admin["Senha"] ?? "papelaria123")
            });
            db.SaveChanges();
        }

        // Dados de exemplo (ligado só em Development, ver appsettings.Development.json)
        if (!config.GetValue<bool>("CarregarDadosDeExemplo") || db.Clientes.Any() || db.Materiais.Any())
            return;

        var hoje = DateTime.Today;

        // ---------- Clientes (fictícios) ----------
        var ana = new Cliente { Nome = "Ana Paula Ribeiro", Telefone = "(16) 99111-2233", Cpf = "529.982.247-25", Cep = "14021-000", Endereco = "Rua das Palmeiras, 120 — Jardim Botânico", Cidade = "Ribeirão Preto", Aniversario = new DateTime(1992, 3, 14), Observacoes = "Prefere tons de rosa e lilás." };
        var bruna = new Cliente { Nome = "Bruna Martins", Telefone = "(16) 98222-3344", Email = "bruna.exemplo@email.com", Endereco = "Av. Independência, 900, ap. 52", Cidade = "Ribeirão Preto" };
        var carla = new Cliente { Nome = "Carla Souza", Telefone = "(11) 97333-4455", Endereco = "Rua Augusta, 1500", Cidade = "São Paulo", Observacoes = "Cliente de fora — enviar pelos Correios." };
        var debora = new Cliente { Nome = "Débora Lima", Telefone = "(16) 99444-5566", Cidade = "Ribeirão Preto", Recorrente = true, Observacoes = "Compra todo mês, paga depois da entrega." };
        var escola = new Cliente { Nome = "Escola Pequeno Saber (Juliana)", Telefone = "(16) 3555-6677", Endereco = "Rua Garibaldi, 450 — Centro", Cidade = "Ribeirão Preto", Recorrente = true, Observacoes = "Pedidos grandes de etiquetas no início do ano letivo." };
        db.Clientes.AddRange(ana, bruna, carla, debora, escola);

        // ---------- Catálogo (exemplo) ----------
        db.Produtos.AddRange(
            new Produto { Nome = "Planner Permanente", Categoria = "Planners", PrecoPadrao = 90m, Descricao = "Capa dura personalizada, wire-o, miolo permanente" },
            new Produto { Nome = "Devocional Permanente", Categoria = "Planners", PrecoPadrao = 72m },
            new Produto { Nome = "365 Mensagens de Afeto", Categoria = "Presentes", PrecoPadrao = 115m },
            new Produto { Nome = "Agenda Diária 2027", Categoria = "Agendas", PrecoPadrao = 92m },
            new Produto { Nome = "Caderno Personalizado", Categoria = "Cadernos", PrecoPadrao = 65m },
            new Produto { Nome = "Etiquetas Personalizadas (kit escolar)", Categoria = "Etiquetas", PrecoPadrao = 15m }
        );
        db.Adicionais.AddRange(
            new AdicionalCatalogo { Nome = "Nome em dourado (hot stamping)", Valor = 10m },
            new AdicionalCatalogo { Nome = "Embalagem para presente", Valor = 8m },
            new AdicionalCatalogo { Nome = "Elástico de fechamento", Valor = 5m },
            new AdicionalCatalogo { Nome = "Bolso interno", Valor = 6m },
            new AdicionalCatalogo { Nome = "Páginas extras (pacote)", Valor = 15m }
        );

        // ---------- Materiais (os que a Dani controla) ----------
        var papelao = new Material { Nome = "Papelão para capas (Paraná 1,9 mm)", Categoria = "Papelão", TipoMedida = TipoMedida.Unidade, QuantidadeAtual = 14, QuantidadeMinima = 20, ValorUnitario = 6.50m, Observacoes = "Folha 80x100, corto no tamanho A5" };
        var offset = new Material { Nome = "Papel offset 90g A4", Categoria = "Papel", TipoMedida = TipoMedida.Unidade, QuantidadeAtual = 6, QuantidadeMinima = 3, ValorUnitario = 32.90m, Observacoes = "Pacote com 500 folhas (miolo)" };
        var couche = new Material { Nome = "Papel couché 150g A4", Categoria = "Papel", TipoMedida = TipoMedida.Unidade, QuantidadeAtual = 120, QuantidadeMinima = 50, ValorUnitario = 0.45m, Observacoes = "Revestimento das capas" };
        var ilhos = new Material { Nome = "Ilhós dourado 5 mm", Categoria = "Ilhós", TipoMedida = TipoMedida.Peso, QuantidadeAtual = 0, QuantidadeMinima = 0.1, ValorUnitario = 180m, Observacoes = "Comprado por peso (aprox. 1.000 ilhós por kg)" };
        var elastico = new Material { Nome = "Elástico roliço (fechamento)", Categoria = "Elástico", TipoMedida = TipoMedida.Metragem, QuantidadeAtual = 25, QuantidadeMinima = 10, ValorUnitario = 1.20m };
        var wireDourado = new Material { Nome = "Wire-o 3/4\" dourado", Categoria = "Wire-o", TipoMedida = TipoMedida.Unidade, QuantidadeAtual = 8, QuantidadeMinima = 15, ValorUnitario = 1.80m };
        var wireBranco = new Material { Nome = "Wire-o 1\" branco", Categoria = "Wire-o", TipoMedida = TipoMedida.Unidade, QuantidadeAtual = 30, QuantidadeMinima = 15, ValorUnitario = 2.10m };
        db.Materiais.AddRange(papelao, offset, couche, ilhos, elastico, wireDourado, wireBranco);

        // ---------- Pedidos (fictícios) ----------
        db.Pedidos.AddRange(
            new Pedido
            {
                Cliente = ana, DataPedido = hoje.AddDays(-6), DataEntrega = hoje.AddDays(2),
                FormaEntrega = FormaEntrega.Entrega, CondicaoPagamento = CondicaoPagamento.Antecipado, Status = StatusPedido.ElaboracaoArte,
                Itens = [new ItemPedido
                {
                    Produto = "Planner Permanente", Quantidade = 1, PrecoUnitario = 100m, Personalizacao = "Capa: \"Ana Paula\", tema floral rosa",
                    Adicionais = [new ItemAdicional { Descricao = "Nome em dourado (hot stamping)", Valor = 10m }]
                }],
                Pagamentos = [new Pagamento { Data = hoje.AddDays(-6), Valor = 100m, Forma = FormaPagamento.Pix }],
                Materiais =
                [
                    new PedidoMaterial { Material = papelao, Quantidade = 2 },
                    new PedidoMaterial { Material = couche, Quantidade = 4 },
                    new PedidoMaterial { Material = wireDourado, Quantidade = 1 },
                    new PedidoMaterial { Material = elastico, Quantidade = 0.3 }
                ]
            },
            new Pedido
            {
                Cliente = bruna, DataPedido = hoje.AddDays(-10), DataEntrega = hoje.AddDays(-1),
                FormaEntrega = FormaEntrega.Retirada, CondicaoPagamento = CondicaoPagamento.Antecipado, Status = StatusPedido.EmProducao,
                Itens =
                [
                    new ItemPedido { Produto = "Agenda Diária 2027", Quantidade = 1, PrecoUnitario = 92m, Personalizacao = "Capa azul, nome \"Bruna\"" },
                    new ItemPedido { Produto = "Agenda Diária 2027", Quantidade = 1, PrecoUnitario = 92m, Personalizacao = "Capa verde-sálvia, nome \"Lúcia\" (presente)" }
                ],
                Pagamentos = [new Pagamento { Data = hoje.AddDays(-10), Valor = 184m, Forma = FormaPagamento.Pix }],
                EstoqueBaixado = true, // as quantidades acima já consideram esta baixa
                Materiais =
                [
                    new PedidoMaterial { Material = papelao, Quantidade = 4 },
                    new PedidoMaterial { Material = offset, Quantidade = 1 },
                    new PedidoMaterial { Material = wireBranco, Quantidade = 2 },
                    new PedidoMaterial { Material = elastico, Quantidade = 0.6 }
                ]
            },
            new Pedido
            {
                Cliente = carla, DataPedido = hoje.AddDays(-8), DataEntrega = hoje,
                FormaEntrega = FormaEntrega.Entrega, ValorFrete = 25m, CondicaoPagamento = CondicaoPagamento.Antecipado, Status = StatusPedido.Pronto,
                Observacoes = "Enviar pelos Correios (Sedex). Embalar para presente.",
                Itens = [new ItemPedido { Produto = "365 Mensagens de Afeto", Quantidade = 1, PrecoUnitario = 115m, Personalizacao = "Dedicatória: \"Para minha mãe, com amor\"" }],
                Pagamentos = [new Pagamento { Data = hoje.AddDays(-8), Valor = 140m, Forma = FormaPagamento.Cartao }]
            },
            new Pedido
            {
                Cliente = escola, DataPedido = hoje.AddDays(-1), DataEntrega = hoje.AddDays(12),
                FormaEntrega = FormaEntrega.Entrega, CondicaoPagamento = CondicaoPagamento.Metade, Status = StatusPedido.Orcamento,
                Observacoes = "Aguardando lista de nomes dos alunos.",
                Itens =
                [
                    new ItemPedido { Produto = "Etiquetas Personalizadas (kit escolar)", Quantidade = 30, PrecoUnitario = 15m, Personalizacao = "Tema fundo do mar, nome de cada aluno" },
                    new ItemPedido { Produto = "Caderno Personalizado", Quantidade = 2, PrecoUnitario = 65m, Personalizacao = "Para as professoras" }
                ]
            },
            new Pedido
            {
                Cliente = debora, DataPedido = hoje.AddDays(-20), DataEntrega = hoje.AddDays(-12),
                FormaEntrega = FormaEntrega.Retirada, CondicaoPagamento = CondicaoPagamento.Depois, Status = StatusPedido.Entregue,
                Itens = [new ItemPedido { Produto = "Devocional Permanente", Quantidade = 1, PrecoUnitario = 72m }]
            },
            new Pedido
            {
                Cliente = ana, DataPedido = hoje.AddDays(-30), DataEntrega = hoje.AddDays(-22),
                FormaEntrega = FormaEntrega.Retirada, CondicaoPagamento = CondicaoPagamento.Antecipado, Status = StatusPedido.Entregue,
                Itens = [new ItemPedido { Produto = "Caderno Personalizado", Quantidade = 1, PrecoUnitario = 65m, Personalizacao = "Capa lilás" }],
                Pagamentos = [new Pagamento { Data = hoje.AddDays(-30), Valor = 65m, Forma = FormaPagamento.Pix }]
            }
        );

        db.SaveChanges();

        // ---------- Histórico do estoque (exemplo) ----------
        var usadosNoPedidoDaBruna = new Dictionary<Material, double> { [papelao] = 4, [offset] = 1, [wireBranco] = 2, [elastico] = 0.6 };
        foreach (var m in new[] { papelao, offset, couche, elastico, wireDourado, wireBranco })
        {
            var inicial = m.QuantidadeAtual + usadosNoPedidoDaBruna.GetValueOrDefault(m);
            db.MovimentacoesEstoque.Add(new MovimentacaoEstoque
            {
                Material = m, Data = hoje.AddDays(-25).AddHours(10), Tipo = TipoMovimentacao.Cadastro,
                Quantidade = inicial, SaldoDepois = inicial, ValorUnitario = m.ValorUnitario, Observacao = "Quantidade inicial"
            });
        }
        db.MovimentacoesEstoque.AddRange(
            new MovimentacaoEstoque { Material = ilhos, Data = hoje.AddDays(-20).AddHours(15), Tipo = TipoMovimentacao.Entrada, Quantidade = 0.3, SaldoDepois = 0.3, ValorUnitario = ilhos.ValorUnitario, Observacao = "Entrada manual (compra/reposição)" },
            new MovimentacaoEstoque { Material = ilhos, Data = hoje.AddDays(-3).AddHours(11), Tipo = TipoMovimentacao.Saida, Quantidade = -0.3, SaldoDepois = 0, ValorUnitario = ilhos.ValorUnitario, Observacao = "Saída manual (uso avulso)" });

        var pedidoBruna = db.Pedidos.First(p => p.EstoqueBaixado);
        foreach (var (m, qtd) in usadosNoPedidoDaBruna)
        {
            db.MovimentacoesEstoque.Add(new MovimentacaoEstoque
            {
                Material = m, Data = hoje.AddDays(-8).AddHours(9), Tipo = TipoMovimentacao.BaixaPedido,
                Quantidade = -qtd, SaldoDepois = m.QuantidadeAtual, ValorUnitario = m.ValorUnitario,
                PedidoId = pedidoBruna.Id, Observacao = $"Pedido #{pedidoBruna.Id}"
            });
        }

        db.SaveChanges();
    }
}
