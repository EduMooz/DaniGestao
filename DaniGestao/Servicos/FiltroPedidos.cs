using System.Globalization;
using DaniGestao.Models;

namespace DaniGestao.Servicos;

/// <summary>
/// Opções de ordenação e filtros da lista de pedidos. Vêm do endereço da página
/// (ex.: /Pedidos?ordem=nome-az&amp;prazoDe=2026-12-01&amp;prazoAte=2026-12-07&amp;pagamento=naopago),
/// por isso dá para atualizar a página ou voltar sem perder o que foi escolhido.
/// </summary>
public class FiltrosPedidos
{
    /// <summary>"numero-desc", "numero-asc", "nome-az", "nome-za" ou vazio (padrão: pelo prazo de entrega).</summary>
    public string? Ordem { get; set; }

    /// <summary>Prazo de entrega a partir deste dia. Sozinho (sem "até") = só este dia.</summary>
    public DateTime? PrazoDe { get; set; }

    /// <summary>Prazo de entrega até este dia. Sozinho (sem "de") = só este dia.</summary>
    public DateTime? PrazoAte { get; set; }

    /// <summary>Retirada no atelier ou Entrega (vazio = as duas).</summary>
    public FormaEntrega? Entrega { get; set; }

    /// <summary>"entregue" ou "naoentregue" (vazio = os dois).</summary>
    public string? Situacao { get; set; }

    /// <summary>"pago", "semvalor" ou "naopago" (vazio = todos).</summary>
    public string? Pagamento { get; set; }

    public static readonly (string Valor, string Nome)[] Ordens =
    [
        ("", "Prazo de entrega (padrão)"),
        (FiltroPedidos.NumeroMaior, "Nº do pedido: maior → menor"),
        (FiltroPedidos.NumeroMenor, "Nº do pedido: menor → maior"),
        (FiltroPedidos.NomeAZ, "Cliente: A → Z"),
        (FiltroPedidos.NomeZA, "Cliente: Z → A")
    ];

    public static readonly (string Valor, string Nome)[] Situacoes =
    [
        (FiltroPedidos.Entregue, "Entregue"),
        (FiltroPedidos.NaoEntregue, "Não entregue")
    ];

    public static readonly (string Valor, string Nome)[] Pagamentos =
    [
        (FiltroPedidos.Pago, "Pago"),
        (FiltroPedidos.SemValor, "Sem valor"),
        (FiltroPedidos.NaoPago, "Não pago")
    ];

    /// <summary>Período do prazo já arrumado: uma data só vira "de = até"; datas invertidas são trocadas.</summary>
    public (DateTime De, DateTime Ate)? Periodo()
    {
        if (PrazoDe is null && PrazoAte is null) return null;
        var de = (PrazoDe ?? PrazoAte)!.Value.Date;
        var ate = (PrazoAte ?? PrazoDe)!.Value.Date;
        return de <= ate ? (de, ate) : (ate, de);
    }

    /// <summary>Quantos filtros estão ligados (a ordenação não conta como filtro).</summary>
    public int QuantidadeFiltros =>
        (Periodo() is null ? 0 : 1) + (Entrega is null ? 0 : 1) +
        (string.IsNullOrEmpty(Situacao) ? 0 : 1) + (string.IsNullOrEmpty(Pagamento) ? 0 : 1);

    public bool TemFiltro => QuantidadeFiltros > 0;

    public bool TemOrdem => !string.IsNullOrEmpty(Ordem);

    /// <summary>Frases curtas dos filtros ligados, para mostrar acima da lista.</summary>
    public List<string> Descricoes()
    {
        var lista = new List<string>();
        if (Periodo() is { } periodo)
            lista.Add(periodo.De == periodo.Ate
                ? $"Prazo em {periodo.De:dd/MM/yyyy}"
                : $"Prazo de {periodo.De:dd/MM/yyyy} a {periodo.Ate:dd/MM/yyyy}");
        if (Entrega is { } entrega)
            lista.Add(entrega == FormaEntrega.Entrega ? "Entrega" : "Retirada no atelier");
        if (Nome(Situacoes, Situacao) is { } situacao) lista.Add(situacao);
        if (Nome(Pagamentos, Pagamento) is { } pagamento) lista.Add(pagamento);
        return lista;
    }

    /// <summary>Valores para colocar nos links (abas, busca), para não perder a ordenação e os filtros.</summary>
    public Dictionary<string, string> ParaRota()
    {
        var rota = new Dictionary<string, string>();
        if (TemOrdem) rota["ordem"] = Ordem!;
        if (PrazoDe is { } de) rota["prazoDe"] = de.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (PrazoAte is { } ate) rota["prazoAte"] = ate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (Entrega is { } entrega) rota["entrega"] = entrega.ToString();
        if (!string.IsNullOrEmpty(Situacao)) rota["situacao"] = Situacao!;
        if (!string.IsNullOrEmpty(Pagamento)) rota["pagamento"] = Pagamento!;
        return rota;
    }

    private static string? Nome((string Valor, string Nome)[] opcoes, string? valor) =>
        opcoes.FirstOrDefault(o => o.Valor == valor).Nome;
}

/// <summary>Aplica a ordenação e os filtros da lista de pedidos.</summary>
public static class FiltroPedidos
{
    public const string NumeroMaior = "numero-desc";
    public const string NumeroMenor = "numero-asc";
    public const string NomeAZ = "nome-az";
    public const string NomeZA = "nome-za";

    public const string Entregue = "entregue";
    public const string NaoEntregue = "naoentregue";

    public const string Pago = "pago";
    public const string SemValor = "semvalor";
    public const string NaoPago = "naopago";

    /// <summary>Compara nomes como no dicionário: sem diferenciar maiúscula, e "Ágata" fica junto do "A".</summary>
    private static readonly StringComparer Nomes =
        StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);

    /// <summary>Situação do pagamento: "semvalor" (total R$ 0,00), "pago" (nada a receber) ou "naopago" (falta receber algo).</summary>
    public static string SituacaoPagamento(Pedido pedido) =>
        pedido.ValorTotal <= 0 ? SemValor
        : pedido.ValorRestante <= 0 ? Pago
        : NaoPago;

    /// <summary>Filtra e ordena. Sem ordem escolhida, mantém a ordem que já veio (pelo prazo).</summary>
    public static List<Pedido> Aplicar(IEnumerable<Pedido> pedidos, FiltrosPedidos filtros)
    {
        var lista = pedidos;

        if (filtros.Periodo() is { } periodo)
            lista = lista.Where(p => p.DataEntrega.Date >= periodo.De && p.DataEntrega.Date <= periodo.Ate);

        if (filtros.Entrega is { } entrega)
            lista = lista.Where(p => p.FormaEntrega == entrega);

        lista = filtros.Situacao switch
        {
            Entregue => lista.Where(p => p.Status == StatusPedido.Entregue),
            // "Não entregue" = ainda em andamento (cancelado não entra: não vai ser entregue)
            NaoEntregue => lista.Where(p => p.Status != StatusPedido.Entregue && p.Status != StatusPedido.Cancelado),
            _ => lista
        };

        lista = filtros.Pagamento switch
        {
            Pago or SemValor => lista.Where(p => SituacaoPagamento(p) == filtros.Pagamento),
            // Pedido cancelado não é cobrado, então não aparece como "não pago"
            NaoPago => lista.Where(p => SituacaoPagamento(p) == NaoPago && p.Status != StatusPedido.Cancelado),
            _ => lista
        };

        lista = filtros.Ordem switch
        {
            NumeroMaior => lista.OrderByDescending(p => p.Id),
            NumeroMenor => lista.OrderBy(p => p.Id),
            NomeAZ => lista.OrderBy(p => p.Cliente?.Nome ?? "", Nomes).ThenByDescending(p => p.Id),
            NomeZA => lista.OrderByDescending(p => p.Cliente?.Nome ?? "", Nomes).ThenByDescending(p => p.Id),
            _ => lista
        };

        return lista.ToList();
    }

    /// <summary>
    /// Escolhe a aba de etapas que combina com os filtros. Se a Dani não clicou em nenhuma aba e ligou um filtro,
    /// mostra todas as etapas (senão, filtrar o prazo da semana passada esconderia os já entregues).
    /// Também troca para "Todos" quando a aba e o filtro se contradizem (ex.: aba "Em aberto" + filtro "Entregue").
    /// </summary>
    public static string AbaEfetiva(string? abaEscolhida, FiltrosPedidos filtros)
    {
        if (string.IsNullOrWhiteSpace(abaEscolhida))
            return filtros.TemFiltro ? "todos" : "abertos";

        var conflito =
            (filtros.Situacao == Entregue && abaEscolhida is not ("todos" or nameof(StatusPedido.Entregue) or "areceber")) ||
            (filtros.Situacao == NaoEntregue && abaEscolhida is nameof(StatusPedido.Entregue) or nameof(StatusPedido.Cancelado)) ||
            (filtros.Pagamento is Pago or SemValor && abaEscolhida == "areceber");
        return conflito ? "todos" : abaEscolhida;
    }
}
