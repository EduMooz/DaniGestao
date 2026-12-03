using System.ComponentModel.DataAnnotations;

namespace DaniGestao.Models;

/// <summary>Etapas de um pedido (substitui a lousa).</summary>
public enum StatusPedido
{
    [Display(Name = "Orçamento")] Orcamento = 0,
    [Display(Name = "Elaboração de arte")] ElaboracaoArte = 1,
    [Display(Name = "Em produção")] EmProducao = 2,
    [Display(Name = "Pronto")] Pronto = 3,
    [Display(Name = "Entregue")] Entregue = 4,
    [Display(Name = "Cancelado")] Cancelado = 5
}

/// <summary>Como o pedido chega ao cliente.</summary>
public enum FormaEntrega
{
    [Display(Name = "Retirada no atelier")] Retirada = 0,
    [Display(Name = "Entrega")] Entrega = 1
}

/// <summary>Regras de pagamento do atelier.</summary>
public enum CondicaoPagamento
{
    /// <summary>Regra padrão para personalizados: paga tudo antes de produzir.</summary>
    [Display(Name = "Antecipado (100% antes)")] Antecipado = 0,

    /// <summary>Pedidos grandes: 50% de entrada e 50% na entrega.</summary>
    [Display(Name = "50% entrada + 50% na entrega")] Metade = 1,

    /// <summary>Clientes fiéis (marcadas no cadastro): pagam depois.</summary>
    [Display(Name = "Pagar depois (cliente fiel)")] Depois = 2
}

/// <summary>Meio usado em um pagamento.</summary>
public enum FormaPagamento
{
    [Display(Name = "Pix")] Pix = 0,
    [Display(Name = "Dinheiro")] Dinheiro = 1,
    [Display(Name = "Cartão")] Cartao = 2,
    [Display(Name = "Transferência")] Transferencia = 3
}

public static class EnumExtensions
{
    // ---------- Status ----------

    public static string Nome(this StatusPedido status) => status switch
    {
        StatusPedido.Orcamento => "Orçamento",
        StatusPedido.ElaboracaoArte => "Elaboração de arte",
        StatusPedido.EmProducao => "Em produção",
        StatusPedido.Pronto => "Pronto",
        StatusPedido.Entregue => "Entregue",
        StatusPedido.Cancelado => "Cancelado",
        _ => status.ToString()
    };

    /// <summary>Classe CSS usada no selo colorido do status.</summary>
    public static string Css(this StatusPedido status) => "status-" + status.ToString().ToLowerInvariant();

    public static string Icone(this StatusPedido status) => status switch
    {
        StatusPedido.Orcamento => "bi-chat-dots",
        StatusPedido.ElaboracaoArte => "bi-palette",
        StatusPedido.EmProducao => "bi-scissors",
        StatusPedido.Pronto => "bi-gift",
        StatusPedido.Entregue => "bi-check2-circle",
        StatusPedido.Cancelado => "bi-x-circle",
        _ => "bi-circle"
    };

    /// <summary>Próxima etapa do fluxo, ou null se o pedido já terminou.</summary>
    public static StatusPedido? Proximo(this StatusPedido status) => status switch
    {
        StatusPedido.Orcamento => StatusPedido.ElaboracaoArte,
        StatusPedido.ElaboracaoArte => StatusPedido.EmProducao,
        StatusPedido.EmProducao => StatusPedido.Pronto,
        StatusPedido.Pronto => StatusPedido.Entregue,
        _ => null
    };

    /// <summary>Etapas do fluxo normal, na ordem (para a linha do tempo).</summary>
    public static readonly StatusPedido[] Fluxo =
        [StatusPedido.Orcamento, StatusPedido.ElaboracaoArte, StatusPedido.EmProducao, StatusPedido.Pronto, StatusPedido.Entregue];

    // ---------- Entrega ----------

    public static string Nome(this FormaEntrega forma) => forma == FormaEntrega.Entrega ? "Entrega" : "Retirada";

    public static string Icone(this FormaEntrega forma) => forma == FormaEntrega.Entrega ? "bi-truck" : "bi-shop";

    // ---------- Condição de pagamento ----------

    public static string Nome(this CondicaoPagamento condicao) => condicao switch
    {
        CondicaoPagamento.Antecipado => "Antecipado",
        CondicaoPagamento.Metade => "50% + 50%",
        CondicaoPagamento.Depois => "Pagar depois",
        _ => condicao.ToString()
    };

    public static string Descricao(this CondicaoPagamento condicao) => condicao switch
    {
        CondicaoPagamento.Antecipado => "Pagamento total antes de começar (arte e produção).",
        CondicaoPagamento.Metade => "50% de entrada para começar e 50% na entrega.",
        CondicaoPagamento.Depois => "Cliente fiel: paga depois da entrega.",
        _ => ""
    };

    // ---------- Forma de pagamento ----------

    public static string Nome(this FormaPagamento forma) => forma switch
    {
        FormaPagamento.Pix => "Pix",
        FormaPagamento.Dinheiro => "Dinheiro",
        FormaPagamento.Cartao => "Cartão",
        FormaPagamento.Transferencia => "Transferência",
        _ => forma.ToString()
    };
}
