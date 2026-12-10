using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using DaniGestao.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

namespace DaniGestao.Data;

/// <summary>
/// Monta as linhas do "Registro de alterações" a partir do ChangeTracker do EF Core.
///
/// O ChangeTracker é o "caderno" em que o EF anota tudo o que foi carregado, criado, alterado ou removido
/// desde o último SaveChanges — inclusive o VALOR ANTIGO de cada campo. Antes de salvar, esta classe lê esse caderno
/// e escreve frases como "Prazo de entrega: 10/12/2026 → 12/12/2026".
///
/// Uso (feito pelo PapelariaContext): Preparar() antes do SaveChanges e Concluir() depois.
/// </summary>
internal sealed class RegistroDeAlteracoes
{
    private static readonly CultureInfo PtBR = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Tabelas que não entram no registro: o próprio registro, o histórico do estoque (já é um histórico) e detalhes internos.</summary>
    private static readonly HashSet<Type> TiposIgnorados = [typeof(RegistroAlteracao), typeof(MovimentacaoEstoque), typeof(ItemAdicional)];

    /// <summary>
    /// Campos que não aparecem: controles internos, dados do arquivo no disco e a quantidade do estoque
    /// (as entradas e saídas já ficam no Histórico do estoque, com motivo e pedido).
    /// </summary>
    private static readonly HashSet<string> CamposIgnorados =
    [
        "Id", "AtualizadoEm", "FretePorUnidade", "ModoPreco", "EstoqueBaixado", "QuantidadeAtual",
        "NomeArquivo", "ContentType", "Tamanho", "EnviadoEm", "PrecoBase", "TempoPrevistoMinutos"
    ];

    /// <summary>Nomes amigáveis para campos sem [Display] no Model.</summary>
    private static readonly Dictionary<string, string> NomesCampos = new()
    {
        ["TempoRealMinutos"] = "Tempo real de produção (min)",
        ["Texto"] = "Texto",
        ["AbrirAutomatico"] = "Abrir o WhatsApp sozinho",
        ["Login"] = "Usuário",
        ["SenhaHash"] = "Senha",
        ["TrocarSenha"] = "Troca de senha obrigatória",
        ["WhatsAppAtelier"] = "WhatsApp do atelier"
    };

    /// <summary>Listas "filhas" que aparecem resumidas dentro do registro do pai (ex.: os itens dentro do pedido).</summary>
    private sealed record Grupo(Type Filho, string ChavePai, Type Pai, string Rotulo);

    private static readonly Grupo[] Grupos =
    [
        new(typeof(ItemPedido), "PedidoId", typeof(Pedido), "Itens"),
        new(typeof(PedidoMaterial), "PedidoId", typeof(Pedido), "Materiais"),
        new(typeof(ProdutoMaterial), "ProdutoId", typeof(Produto), "Ficha de materiais")
    ];

    private readonly PapelariaContext db;
    private readonly string usuario;
    private readonly DateTime agora = DateTime.Now;

    /// <summary>Alterações e exclusões: já ficam prontas antes de salvar (depois, os valores antigos somem).</summary>
    private readonly List<RegistroAlteracao> prontos = [];

    /// <summary>Criações: o Id (ex.: nº do pedido) só existe depois de salvar, então terminam no Concluir().</summary>
    private readonly List<EntityEntry> criados = [];

    private readonly Dictionary<int, string> nomesClientes = [];
    private readonly Dictionary<int, string> nomesMateriais = [];

    /// <summary>Pedidos excluídos agora: o número deles pode ser usado de novo, então o histórico antigo é desligado deles.</summary>
    public List<int> PedidosExcluidos { get; } = [];

    public bool Vazio => prontos.Count == 0 && criados.Count == 0;

    private RegistroDeAlteracoes(PapelariaContext db, string usuario)
    {
        this.db = db;
        this.usuario = usuario;
    }

    // ==========================================================
    // Antes de salvar
    // ==========================================================

    public static RegistroDeAlteracoes Preparar(PapelariaContext db, string usuario)
    {
        var registro = new RegistroDeAlteracoes(db, usuario);
        db.ChangeTracker.DetectChanges();

        var mudancas = db.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Where(e => !TiposIgnorados.Contains(e.Entity.GetType()))
            .ToList();
        if (mudancas.Count == 0) return registro;

        var excluidos = mudancas
            .Where(e => e.State == EntityState.Deleted)
            .Select(e => (e.Entity.GetType(), Id: (int)e.OriginalValues["Id"]!))
            .ToHashSet();
        registro.PedidosExcluidos.AddRange(excluidos.Where(x => x.Item1 == typeof(Pedido)).Select(x => x.Id));

        var alterados = new Dictionary<(Type, int), RegistroAlteracao>();

        foreach (var entrada in mudancas.Where(e => !Grupos.Any(g => g.Filho == e.Entity.GetType())))
        {
            // Pagamento/foto de um pedido que está sendo criado ou excluído agora: o registro do pedido já conta
            if (PaiCriadoOuExcluido(entrada, "PedidoId", typeof(Pedido), excluidos)) continue;

            switch (entrada.State)
            {
                case EntityState.Added:
                    registro.criados.Add(entrada);
                    break;

                case EntityState.Modified:
                    var linha = registro.NovaLinha(AcaoRegistro.Alterou, entrada, entrada.OriginalValues);
                    linha.Detalhe = registro.Diferencas(entrada);
                    alterados[(entrada.Entity.GetType(), (int)entrada.OriginalValues["Id"]!)] = linha;
                    break;

                case EntityState.Deleted:
                    var excluido = registro.NovaLinha(AcaoRegistro.Excluiu, entrada, entrada.OriginalValues);
                    excluido.Detalhe = registro.Resumo(entrada, entrada.OriginalValues);
                    if (entrada.Entity is Pedido) excluido.PedidoId = null; // o número pode voltar a ser usado
                    registro.prontos.Add(excluido);
                    break;
            }
        }

        // Itens, materiais e ficha: um resumo "antes → depois" dentro do registro do pai
        foreach (var grupo in Grupos)
        {
            var pais = mudancas
                .Where(e => e.Entity.GetType() == grupo.Filho)
                .Where(e => !PaiCriadoOuExcluido(e, grupo.ChavePai, grupo.Pai, excluidos))
                .Select(e => (int)(e.State == EntityState.Deleted ? e.OriginalValues : e.CurrentValues)[grupo.ChavePai]!)
                .Distinct();

            foreach (var paiId in pais)
            {
                var resumo = registro.ResumoDoGrupo(grupo, paiId);
                if (resumo is null) continue;

                if (!alterados.TryGetValue((grupo.Pai, paiId), out var linhaPai))
                {
                    var entradaPai = db.ChangeTracker.Entries()
                        .FirstOrDefault(e => e.Entity.GetType() == grupo.Pai && (int)e.CurrentValues["Id"]! == paiId);
                    linhaPai = entradaPai is not null
                        ? registro.NovaLinha(AcaoRegistro.Alterou, entradaPai, entradaPai.OriginalValues)
                        : new RegistroAlteracao
                        {
                            Acao = AcaoRegistro.Alterou,
                            Entidade = NomeEntidade(grupo.Pai),
                            EntidadeId = paiId,
                            PedidoId = grupo.Pai == typeof(Pedido) ? paiId : null,
                            Descricao = grupo.Pai == typeof(Pedido) ? $"Pedido nº {paiId}" : $"{NomeEntidade(grupo.Pai)} nº {paiId}"
                        };
                    alterados[(grupo.Pai, paiId)] = linhaPai;
                }
                linhaPai.Detalhe = Juntar(linhaPai.Detalhe, resumo);
            }
        }

        // Só fica o que mudou de verdade (ex.: salvar o formulário sem mexer em nada não gera registro)
        registro.prontos.AddRange(alterados.Values.Where(l => !string.IsNullOrEmpty(l.Detalhe)));
        return registro;
    }

    // ==========================================================
    // Depois de salvar
    // ==========================================================

    /// <summary>Termina as criações (agora com o Id de verdade) e devolve todas as linhas para gravar.</summary>
    public List<RegistroAlteracao> Concluir()
    {
        foreach (var entrada in criados)
        {
            var linha = NovaLinha(AcaoRegistro.Criou, entrada, entrada.CurrentValues);
            linha.Detalhe = Resumo(entrada, entrada.CurrentValues);
            prontos.Add(linha);
        }
        foreach (var linha in prontos)
        {
            linha.Usuario = Cortar(usuario, 60)!;
            linha.Data = agora;
            linha.Descricao = Cortar(linha.Descricao, 150)!;
            linha.Detalhe = Cortar(linha.Detalhe, 2000);
        }
        return prontos;
    }

    // ==========================================================
    // Montagem das frases
    // ==========================================================

    private RegistroAlteracao NovaLinha(AcaoRegistro acao, EntityEntry entrada, PropertyValues valores)
    {
        var tipo = entrada.Entity.GetType();
        var id = (int)valores["Id"]!;
        return new RegistroAlteracao
        {
            Acao = acao,
            Entidade = NomeEntidade(tipo),
            EntidadeId = id,
            PedidoId = tipo == typeof(Pedido) ? id : Valor<int?>(valores, "PedidoId"),
            Descricao = Descricao(tipo, id, valores)
        };
    }

    /// <summary>"Campo: antes → depois" de cada campo alterado, separados por " · ".</summary>
    private string? Diferencas(EntityEntry entrada)
    {
        var partes = new List<string>();
        foreach (var campo in entrada.Properties)
        {
            var meta = campo.Metadata;
            if (!campo.IsModified || meta.IsPrimaryKey() || CamposIgnorados.Contains(meta.Name)) continue;
            if (Equals(campo.OriginalValue, campo.CurrentValue)) continue;

            if (meta.Name == "SenhaHash")
                partes.Add("Senha alterada");
            else
                partes.Add($"{NomeCampo(meta)}: {Formatar(meta, campo.OriginalValue)} → {Formatar(meta, campo.CurrentValue)}");
        }
        return partes.Count == 0 ? null : string.Join(" · ", partes);
    }

    /// <summary>Compara a lista filha antes e depois (ex.: os itens do pedido). Null = não mudou nada.</summary>
    private string? ResumoDoGrupo(Grupo grupo, int paiId)
    {
        var antes = new List<string>();
        var depois = new List<string>();
        foreach (var e in db.ChangeTracker.Entries().Where(x => x.Entity.GetType() == grupo.Filho).ToList())
        {
            var valoresChave = e.State == EntityState.Deleted ? e.OriginalValues : e.CurrentValues;
            if (valoresChave[grupo.ChavePai] is not int id || id != paiId) continue;

            if (e.State is EntityState.Deleted or EntityState.Modified or EntityState.Unchanged)
                antes.Add(TextoFilho(grupo.Filho, e.OriginalValues));
            if (e.State is EntityState.Added or EntityState.Modified or EntityState.Unchanged)
                depois.Add(TextoFilho(grupo.Filho, e.CurrentValues));
        }
        antes.Sort(StringComparer.Ordinal);
        depois.Sort(StringComparer.Ordinal);
        if (antes.SequenceEqual(depois)) return null;

        static string Lista(List<string> l) => l.Count == 0 ? "(nenhum)" : string.Join("; ", l);
        return $"{grupo.Rotulo}: {Lista(antes)} → {Lista(depois)}";
    }

    /// <summary>Texto de um item / material da lista filha.</summary>
    private string TextoFilho(Type tipo, PropertyValues v)
    {
        if (tipo == typeof(ItemPedido))
        {
            var texto = $"{v["Produto"]} × {v["Quantidade"]} ({Real((decimal)v["PrecoUnitario"]!)})";
            var personalizacao = (v["Personalizacao"] as string)?.Trim();
            return string.IsNullOrEmpty(personalizacao) ? texto : $"{texto} \"{Cortar(personalizacao, 40)}\"";
        }
        // PedidoMaterial e ProdutoMaterial
        return $"{NomeMaterial((int)v["MaterialId"]!)} × {Numero((double)v["Quantidade"]!)}";
    }

    private static string Descricao(Type tipo, int id, PropertyValues v) => tipo.Name switch
    {
        nameof(Pedido) => $"Pedido nº {id}",
        nameof(Cliente) => $"Cliente {v["Nome"]}",
        nameof(Pagamento) => $"Pagamento do pedido nº {v["PedidoId"]}",
        nameof(ArquivoPedido) => $"{Formatar(v["Tipo"])} do pedido nº {v["PedidoId"]}",
        nameof(Material) => $"Material {v["Nome"]}",
        nameof(Produto) => $"Produto {v["Nome"]}",
        nameof(AdicionalCatalogo) => $"Adicional {v["Nome"]}",
        nameof(Usuario) => $"Usuário {v["Login"]}",
        nameof(ConfiguracaoPrecificacao) => "Configuração da precificação",
        nameof(ConfiguracaoSistema) => "Configurações do sistema",
        nameof(CustoFixo) => $"Custo fixo {v["Descricao"]}",
        nameof(MensagemWhatsApp) => $"Mensagem do WhatsApp \"{v["Chave"]}\"",
        _ => $"{NomeEntidade(tipo)} nº {id}"
    };

    /// <summary>Resumo usado ao criar e ao excluir (o que era / o que ficou).</summary>
    private string? Resumo(EntityEntry entrada, PropertyValues v) => entrada.Entity switch
    {
        Pedido p => Juntar(
            $"Cliente: {NomeCliente((int)v["ClienteId"]!)} · Prazo: {(DateTime)v["DataEntrega"]!:dd/MM/yyyy} · " +
            $"{Formatar(v["FormaEntrega"])} · Total: {Real(p.ValorTotal)}",
            p.Itens.Count == 0 ? null : "Itens: " + string.Join("; ", p.Itens.Select(i => $"{i.Produto} × {i.Quantidade}"))),
        Pagamento => Juntar($"{Real((decimal)v["Valor"]!)} ({Formatar(v["Forma"])}) em {(DateTime)v["Data"]!:dd/MM/yyyy}",
            v["Observacao"] as string),
        ArquivoPedido => v["NomeOriginal"] as string,
        Material => $"Valor unitário: {Real((decimal)v["ValorUnitario"]!)}",
        Produto => $"Preço: {Real((decimal)v["PrecoPadrao"]!)}",
        AdicionalCatalogo => $"Valor: {Real((decimal)v["Valor"]!)}",
        CustoFixo => $"Valor: {Real((decimal)v["Valor"]!)}",
        _ => null
    };

    // ==========================================================
    // Apoio
    // ==========================================================

    /// <summary>
    /// True quando o pai (ex.: o pedido do pagamento) está sendo criado ou excluído neste mesmo salvamento.
    /// Pai sendo criado = a chave ainda é "temporária" (o EF só sabe o número de verdade depois de salvar).
    /// </summary>
    private static bool PaiCriadoOuExcluido(EntityEntry e, string chavePai, Type tipoPai, HashSet<(Type, int)> excluidos)
    {
        if (e.Metadata.FindProperty(chavePai) is null) return false;
        var campo = e.Property(chavePai);
        if (e.State == EntityState.Added && campo.IsTemporary) return true;
        var valor = e.State == EntityState.Deleted ? campo.OriginalValue : campo.CurrentValue;
        return valor is int id && excluidos.Contains((tipoPai, id));
    }

    public static string NomeEntidade(Type tipo) => tipo.Name switch
    {
        nameof(ArquivoPedido) => "Arquivo",
        nameof(AdicionalCatalogo) => "Adicional",
        nameof(Usuario) => "Usuário",
        nameof(ConfiguracaoPrecificacao) => "Precificação",
        nameof(ConfiguracaoSistema) => "Configurações",
        nameof(CustoFixo) => "Custo fixo",
        nameof(MensagemWhatsApp) => "Mensagem",
        _ => tipo.Name
    };

    /// <summary>Nome do campo como aparece na tela: o [Display(Name = ...)] do Model.</summary>
    private static string NomeCampo(IProperty meta)
    {
        var display = meta.PropertyInfo?.GetCustomAttribute<DisplayAttribute>()?.Name;
        if (!string.IsNullOrEmpty(display)) return display;
        if (NomesCampos.TryGetValue(meta.Name, out var nome)) return nome;
        // "DataEntrega" → "Data entrega"
        var separado = Regex.Replace(meta.Name, "(?<=[a-z])([A-Z])", " $1").ToLower(PtBR);
        return char.ToUpper(separado[0], PtBR) + separado[1..];
    }

    private string Formatar(IProperty meta, object? valor) =>
        meta.Name == "ClienteId" && valor is int id ? NomeCliente(id)
        : meta.Name == "MaterialId" && valor is int idMaterial ? NomeMaterial(idMaterial)
        : valor is decimal d && meta.Name.Contains("Percentual") ? $"{d.ToString("0.##", PtBR)}%"
        : Formatar(valor);

    /// <summary>Valor como a Dani leria: datas dd/MM/aaaa, R$, Sim/Não, nome da etapa...</summary>
    private static string Formatar(object? valor) => valor switch
    {
        null => "(vazio)",
        string s when string.IsNullOrWhiteSpace(s) => "(vazio)",
        string s => Cortar(s.ReplaceLineEndings(" ").Trim(), 80)!,
        DateTime dt => dt.TimeOfDay == TimeSpan.Zero ? dt.ToString("dd/MM/yyyy", PtBR) : dt.ToString("dd/MM/yyyy HH:mm", PtBR),
        decimal d => Real(d),
        double n => Numero(n),
        bool b => b ? "Sim" : "Não",
        Enum e => NomeEnum(e),
        _ => Convert.ToString(valor, PtBR) ?? ""
    };

    private static string NomeEnum(Enum valor) =>
        valor.GetType().GetField(valor.ToString())?.GetCustomAttribute<DisplayAttribute>()?.Name ?? valor.ToString();

    private string NomeCliente(int id)
    {
        if (nomesClientes.TryGetValue(id, out var nome)) return nome;
        nome = db.Clientes.Local.FirstOrDefault(c => c.Id == id)?.Nome
               ?? db.Clientes.AsNoTracking().Where(c => c.Id == id).Select(c => c.Nome).FirstOrDefault()
               ?? $"cliente nº {id}";
        return nomesClientes[id] = nome;
    }

    private string NomeMaterial(int id)
    {
        if (nomesMateriais.TryGetValue(id, out var nome)) return nome;
        nome = db.Materiais.Local.FirstOrDefault(m => m.Id == id)?.Nome
               ?? db.Materiais.AsNoTracking().Where(m => m.Id == id).Select(m => m.Nome).FirstOrDefault()
               ?? $"material nº {id}";
        return nomesMateriais[id] = nome;
    }

    private static T? Valor<T>(PropertyValues valores, string campo) =>
        valores.Properties.Any(p => p.Name == campo) ? (T?)valores[campo] : default;

    private static string Real(decimal valor) => valor.ToString("C", PtBR);

    private static string Numero(double valor) => valor.ToString("0.###", PtBR);

    private static string? Juntar(string? a, string? b) =>
        string.IsNullOrEmpty(a) ? b : string.IsNullOrEmpty(b) ? a : $"{a} · {b}";

    public static string? Cortar(string? texto, int maximo) =>
        texto is null || texto.Length <= maximo ? texto : texto[..(maximo - 1)] + "…";
}
