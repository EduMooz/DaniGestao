using System.Data;
using DaniGestao.Models;
using DaniGestao.Servicos;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Data;

/// <summary>Cria o usuário inicial e, se configurado, dados fictícios para demonstração.</summary>
public static class DbInicializador
{
    /// <summary>
    /// JEITO ANTIGO (antes das Migrations): acrescenta as colunas criadas em versões novas, sem apagar os dados.
    /// Hoje só é usado para "adotar" um banco criado antes das Migrations (veja AtualizacaoBanco).
    /// NÃO acrescente nada aqui: mudança nova no banco = nova migration (Add-Migration NomeDaMudanca).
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

        // ---------- Precificação (versão da planilha da Dani) ----------
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "ConfiguracoesPrecificacao" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_ConfiguracoesPrecificacao" PRIMARY KEY AUTOINCREMENT,
                "SalarioDesejado" TEXT NOT NULL,
                "DiasPorMes" INTEGER NOT NULL,
                "HorasPorDia" INTEGER NOT NULL,
                "PercentualLucroPadrao" TEXT NOT NULL,
                "PercentualCartao" TEXT NOT NULL,
                "InsumosIniciaisCarregados" INTEGER NOT NULL DEFAULT 0,
                "ValorTaxaUrgencia" TEXT NOT NULL DEFAULT '15.0'
            );
            """);
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "CustosFixos" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_CustosFixos" PRIMARY KEY AUTOINCREMENT,
                "Descricao" TEXT NOT NULL,
                "Valor" TEXT NOT NULL,
                "Observacao" TEXT NULL
            );
            """);
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "ProdutoMateriais" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_ProdutoMateriais" PRIMARY KEY AUTOINCREMENT,
                "ProdutoId" INTEGER NOT NULL,
                "MaterialId" INTEGER NOT NULL,
                "Quantidade" REAL NOT NULL,
                CONSTRAINT "FK_ProdutoMateriais_Produtos_ProdutoId" FOREIGN KEY ("ProdutoId") REFERENCES "Produtos" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_ProdutoMateriais_Materiais_MaterialId" FOREIGN KEY ("MaterialId") REFERENCES "Materiais" ("Id") ON DELETE RESTRICT
            );
            """);
        db.Database.ExecuteSqlRaw("""CREATE INDEX IF NOT EXISTS "IX_ProdutoMateriais_ProdutoId" ON "ProdutoMateriais" ("ProdutoId");""");
        db.Database.ExecuteSqlRaw("""CREATE INDEX IF NOT EXISTS "IX_ProdutoMateriais_MaterialId" ON "ProdutoMateriais" ("MaterialId");""");

        AdicionarColunaSeFaltar(db, "ConfiguracoesPrecificacao", "InsumosIniciaisCarregados", "INTEGER NOT NULL DEFAULT 0");
        AdicionarColunaSeFaltar(db, "ConfiguracoesPrecificacao", "ValorTaxaUrgencia", "TEXT NOT NULL DEFAULT '15.0'");
        AdicionarColunaSeFaltar(db, "Pedidos", "TaxaUrgencia", "TEXT NOT NULL DEFAULT '0.0'");
        AdicionarColunaSeFaltar(db, "Produtos", "TempoProducaoMinutos", "INTEGER NOT NULL DEFAULT 0");
        AdicionarColunaSeFaltar(db, "Produtos", "PecasPorLote", "INTEGER NOT NULL DEFAULT 1");
        AdicionarColunaSeFaltar(db, "Produtos", "PercentualLucro", "TEXT NOT NULL DEFAULT '30.0'");
        AdicionarColunaSeFaltar(db, "ItensPedido", "ProdutoId", "INTEGER NULL");
        AdicionarColunaSeFaltar(db, "ItensPedido", "TempoPrevistoMinutos", "REAL NOT NULL DEFAULT 0");
        AdicionarColunaSeFaltar(db, "Pedidos", "TempoRealMinutos", "INTEGER NULL");
        AdicionarColunaSeFaltar(db, "Pedidos", "Historico", "INTEGER NOT NULL DEFAULT 0");
        AdicionarColunaSeFaltar(db, "Pedidos", "CustoInformado", "TEXT NULL");
        AdicionarColunaSeFaltar(db, "Materiais", "ControlaEstoque", "INTEGER NOT NULL DEFAULT 1");
        // Materiais de pedidos antigos foram escolhidos à mão: ficam como "extra" (DEFAULT 1) e não são recalculados
        AdicionarColunaSeFaltar(db, "PedidoMateriais", "Extra", "INTEGER NOT NULL DEFAULT 1");

        // Tabela nova: mensagens do WhatsApp cadastradas pela Dani
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "MensagensWhatsApp" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_MensagensWhatsApp" PRIMARY KEY AUTOINCREMENT,
                "Chave" TEXT NOT NULL,
                "Texto" TEXT NOT NULL
            );
            """);
        db.Database.ExecuteSqlRaw("""CREATE UNIQUE INDEX IF NOT EXISTS "IX_MensagensWhatsApp_Chave" ON "MensagensWhatsApp" ("Chave");""");
        AdicionarColunaSeFaltar(db, "MensagensWhatsApp", "AbrirAutomatico", "INTEGER NULL");

        ConverterUnidadesAntigas(db);
    }

    /// <summary>
    /// Unidades novas (iguais às da planilha): un, cm e ml.
    /// Metragem (m) vira centímetro: quantidades × 100 e valor por unidade ÷ 100 (o valor total não muda).
    /// Peso (kg) vira unidade, com os mesmos números.
    /// </summary>
    private static void ConverterUnidadesAntigas(PapelariaContext db)
    {
        using var transacao = db.Database.BeginTransaction();
        const string emMetro = """(SELECT "Id" FROM "Materiais" WHERE "TipoMedida" = 'Metragem')""";

        db.Database.ExecuteSqlRaw($"""
            UPDATE "PedidoMateriais" SET "Quantidade" = "Quantidade" * 100 WHERE "MaterialId" IN {emMetro};
            """);
        db.Database.ExecuteSqlRaw($"""
            UPDATE "MovimentacoesEstoque"
               SET "Quantidade" = "Quantidade" * 100,
                   "SaldoDepois" = "SaldoDepois" * 100,
                   "ValorUnitario" = printf('%.6f', CAST("ValorUnitario" AS REAL) / 100)
             WHERE "MaterialId" IN {emMetro};
            """);
        db.Database.ExecuteSqlRaw("""
            UPDATE "Materiais"
               SET "QuantidadeAtual" = "QuantidadeAtual" * 100,
                   "QuantidadeMinima" = "QuantidadeMinima" * 100,
                   "ValorUnitario" = printf('%.6f', CAST("ValorUnitario" AS REAL) / 100),
                   "FretePorUnidade" = printf('%.6f', CAST("FretePorUnidade" AS REAL) / 100),
                   "TipoMedida" = 'Centimetro'
             WHERE "TipoMedida" = 'Metragem';
            """);
        db.Database.ExecuteSqlRaw("""UPDATE "Materiais" SET "TipoMedida" = 'Unidade' WHERE "TipoMedida" = 'Peso';""");

        transacao.Commit();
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

    /// <summary>Custos fixos da planilha da Dani (aba "Custos Fixos") — total R$ 3.654,79.</summary>
    private static IEnumerable<CustoFixo> CustosFixosDaPlanilha() =>
    [
        new() { Descricao = "DAS", Valor = 90m },
        new() { Descricao = "ChatGPT", Valor = 40m },
        new() { Descricao = "Canva", Valor = 39.16m },
        new() { Descricao = "Marketing", Valor = 100m },
        new() { Descricao = "Manutenção maquinário", Valor = 300m },
        new() { Descricao = "Telefone", Valor = 56m },
        new() { Descricao = "Drive Criativa", Valor = 16.99m, Observacao = "Assinatura" },
        new() { Descricao = "Clube Criativa", Valor = 59.29m, Observacao = "Assinatura até Jan/27" },
        new() { Descricao = "Personalizados", Valor = 29.68m, Observacao = "Assinatura até Jan/27" },
        new() { Descricao = "MDM", Valor = 224m, Observacao = "Assinatura" },
        new() { Descricao = "10 passos", Valor = 112.42m, Observacao = "Assinatura até Nov/26" },
        new() { Descricao = "Topos de Bolo", Valor = 37.25m, Observacao = "Assinatura até Set/26" },
        new() { Descricao = "Investimento", Valor = 100m },
        new() { Descricao = "Férias", Valor = 250m },
        new() { Descricao = "13º Salário", Valor = 200m },
        new() { Descricao = "Salário", Valor = 2000m }
    ];

    /// <summary>
    /// Compatibilidade com as versões antigas: a senha inicial ficava no appsettings.json ("AdminInicial:Senha").
    /// Se esse arquivo antigo ainda estiver no computador e a usuária ainda usar essa senha, liga a troca obrigatória
    /// (Usuario.TrocarSenha) — assim a proteção continua mesmo depois que a senha sair do arquivo.
    /// </summary>
    public static void MarcarSenhaInicialAntiga(PapelariaContext db, IConfiguration config)
    {
        var senhaAntiga = config["AdminInicial:Senha"];
        if (string.IsNullOrEmpty(senhaAntiga)) return;

        var marcou = false;
        foreach (var usuario in db.Usuarios.Where(u => !u.TrocarSenha).ToList())
        {
            if (!SenhaHelper.Verificar(senhaAntiga, usuario.SenhaHash)) continue;
            usuario.TrocarSenha = true;
            marcou = true;
        }
        if (marcou) db.SaveChanges();
    }

    public static void Popular(PapelariaContext db, IConfiguration config)
    {
        // Usuário: não é mais criado aqui com uma senha fixa do appsettings.json.
        // Num sistema novo (sem nenhum usuário), a tela de login manda para o "Primeiro acesso",
        // onde a própria Dani cria o usuário e uma senha forte (ContaController.PrimeiroAcesso).
        MarcarSenhaInicialAntiga(db, config);

        // Precificação: valores da planilha da Dani (só na primeira vez; depois ela altera na tela Precificação)
        if (!db.ConfiguracoesPrecificacao.Any())
        {
            db.ConfiguracoesPrecificacao.Add(new ConfiguracaoPrecificacao());
            if (!db.CustosFixos.Any())
                db.CustosFixos.AddRange(CustosFixosDaPlanilha());
            db.SaveChanges();
        }

        // Dados de exemplo (ligado só em Development, ver appsettings.Development.json)
        if (config.GetValue<bool>("CarregarDadosDeExemplo") && !db.Clientes.Any() && !db.Materiais.Any())
            CarregarExemplos(db);

        // Insumos da planilha da Dani (uma vez só; os novos são cadastrados à mão no Estoque)
        CarregarInsumosIniciais(db);
        CorrigirValoresArredondados(db);
    }

    /// <summary>
    /// Insumos cadastrados com o valor por unidade arredondado para 2 casas (ex.: R$ 0,10 em vez de R$ 0,096)
    /// voltam para o valor exato da planilha (valor pago ÷ quantidade). Em quantidades grandes,
    /// o arredondamento muda o custo da peça (219 impressões: R$ 21,90 em vez de R$ 21,02).
    /// Só mexe quando o valor gravado é exatamente o arredondamento: um valor diferente (preço novo) não é tocado.
    /// </summary>
    private static void CorrigirValoresArredondados(PapelariaContext db)
    {
        var planilha = InsumosPlanilha.Lista
            .Where(i => i.QuantidadeComprada > 0)
            .GroupBy(i => i.Nome.ToLower())
            .ToDictionary(g => g.Key, g => Math.Round(g.First().ValorPago / (decimal)g.First().QuantidadeComprada, 6));

        var corrigiu = false;
        foreach (var material in db.Materiais.ToList())
        {
            if (!planilha.TryGetValue(material.Nome.ToLower(), out var exato)) continue;
            if (material.ValorUnitario != exato && material.ValorUnitario == Math.Round(exato, 2))
            {
                material.ValorUnitario = exato;
                corrigiu = true;
            }
        }
        if (corrigiu) db.SaveChanges();
    }

    /// <summary>
    /// Cadastra os insumos da planilha que ainda não existem (pelo nome). Roda uma única vez:
    /// se a Dani excluir algum depois, ele não volta.
    /// Entram sem controle de estoque (a planilha tem a quantidade comprada, não a que tem hoje);
    /// para controlar o estoque de um deles, é só editar, marcar a opção e informar a quantidade.
    /// </summary>
    private static void CarregarInsumosIniciais(PapelariaContext db)
    {
        var cfg = db.ConfiguracoesPrecificacao.OrderBy(c => c.Id).First();
        if (cfg.InsumosIniciaisCarregados) return;

        var nomes = db.Materiais.Select(m => m.Nome.ToLower()).ToList().ToHashSet();
        var ptBR = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");
        foreach (var insumo in InsumosPlanilha.Lista)
        {
            if (!nomes.Add(insumo.Nome.ToLower())) continue;
            db.Materiais.Add(new Material
            {
                Nome = insumo.Nome,
                Categoria = insumo.Categoria,
                TipoMedida = insumo.Medida,
                ControlaEstoque = false,
                QuantidadeAtual = insumo.QuantidadeComprada,
                QuantidadeMinima = 0,
                ValorUnitario = insumo.QuantidadeComprada > 0
                    ? Math.Round(insumo.ValorPago / (decimal)insumo.QuantidadeComprada, 6)
                    : insumo.ValorPago,
                Observacoes = $"Compra: {insumo.ValorPago.ToString("C", ptBR)} por {insumo.Medida.Formatar(insumo.QuantidadeComprada)}",
                AtualizadoEm = DateTime.Now
            });
        }

        cfg.InsumosIniciaisCarregados = true;
        db.SaveChanges();
    }

    /// <summary>Dados fictícios para demonstração (clientes, catálogo, materiais e pedidos).</summary>
    private static void CarregarExemplos(PapelariaContext db)
    {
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
        var ilhos = new Material { Nome = "Ilhós dourado 5 mm", Categoria = "Ilhós", TipoMedida = TipoMedida.Unidade, QuantidadeAtual = 0, QuantidadeMinima = 100, ValorUnitario = 0.18m, Observacoes = "Pacote com 1.000" };
        var elastico = new Material { Nome = "Elástico roliço (fechamento)", Categoria = "Elástico", TipoMedida = TipoMedida.Centimetro, QuantidadeAtual = 2500, QuantidadeMinima = 1000, ValorUnitario = 0.012m };
        var impressao = new Material { Nome = "Impressão colorida", Categoria = "Impressão", TipoMedida = TipoMedida.Unidade, ControlaEstoque = false, QuantidadeAtual = 2000, ValorUnitario = 0.096m, Observacoes = "Custo da tinta por página (sem controle de estoque)" };
        var wireDourado = new Material { Nome = "Wire-o 3/4\" dourado", Categoria = "Wire-o", TipoMedida = TipoMedida.Unidade, QuantidadeAtual = 8, QuantidadeMinima = 15, ValorUnitario = 1.80m };
        var wireBranco = new Material { Nome = "Wire-o 1\" branco", Categoria = "Wire-o", TipoMedida = TipoMedida.Unidade, QuantidadeAtual = 30, QuantidadeMinima = 15, ValorUnitario = 2.10m };
        db.Materiais.AddRange(papelao, offset, couche, ilhos, elastico, wireDourado, wireBranco, impressao);

        // Ficha de custo do Planner Permanente (exemplo)
        var planner = db.Produtos.Local.First(p => p.Nome == "Planner Permanente");
        planner.TempoProducaoMinutos = 60;
        planner.Materiais =
        [
            new ProdutoMaterial { Material = papelao, Quantidade = 2 },
            new ProdutoMaterial { Material = couche, Quantidade = 4 },
            new ProdutoMaterial { Material = wireDourado, Quantidade = 1 },
            new ProdutoMaterial { Material = elastico, Quantidade = 30 },
            new ProdutoMaterial { Material = impressao, Quantidade = 120 }
        ];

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
                    new PedidoMaterial { Material = elastico, Quantidade = 30 }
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
                    new PedidoMaterial { Material = elastico, Quantidade = 60 }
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
        var usadosNoPedidoDaBruna = new Dictionary<Material, double> { [papelao] = 4, [offset] = 1, [wireBranco] = 2, [elastico] = 60 };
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
            new MovimentacaoEstoque { Material = ilhos, Data = hoje.AddDays(-20).AddHours(15), Tipo = TipoMovimentacao.Entrada, Quantidade = 300, SaldoDepois = 300, ValorUnitario = ilhos.ValorUnitario, Observacao = "Entrada manual (compra/reposição)" },
            new MovimentacaoEstoque { Material = ilhos, Data = hoje.AddDays(-3).AddHours(11), Tipo = TipoMovimentacao.Saida, Quantidade = -300, SaldoDepois = 0, ValorUnitario = ilhos.ValorUnitario, Observacao = "Saída manual (uso avulso)" });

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
