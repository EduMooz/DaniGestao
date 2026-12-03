using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DaniGestao.Models;

/// <summary>Pedido/encomenda de um cliente (substitui o papel e a lousa).</summary>
public class Pedido
{
    public int Id { get; set; }

    [Display(Name = "Cliente")]
    [Range(1, int.MaxValue, ErrorMessage = "Escolha o cliente.")]
    public int ClienteId { get; set; }

    public Cliente? Cliente { get; set; }

    [Display(Name = "Data do pedido")]
    [DataType(DataType.Date)]
    [Required(ErrorMessage = "Informe a data do pedido.")]
    public DateTime DataPedido { get; set; } = DateTime.Today;

    [Display(Name = "Prazo de entrega")]
    [DataType(DataType.Date)]
    [Required(ErrorMessage = "Informe o prazo de entrega.")]
    public DateTime DataEntrega { get; set; } = DateTime.Today.AddDays(7);

    [Display(Name = "Entrega ou retirada")]
    public FormaEntrega FormaEntrega { get; set; } = FormaEntrega.Retirada;

    [Display(Name = "Endereço de entrega")]
    [StringLength(250, ErrorMessage = "Máximo de 250 caracteres.")]
    public string? EnderecoEntrega { get; set; }

    /// <summary>Frete cobrado da cliente (só quando é entrega). Entra no total do pedido.</summary>
    [Display(Name = "Valor do frete (R$)")]
    [Range(0.0, 100000.0, ErrorMessage = "Valor do frete inválido.")]
    public decimal ValorFrete { get; set; }

    [Display(Name = "Condição de pagamento")]
    public CondicaoPagamento CondicaoPagamento { get; set; } = CondicaoPagamento.Antecipado;

    [Display(Name = "Status")]
    public StatusPedido Status { get; set; } = StatusPedido.Orcamento;

    [Display(Name = "Observações gerais")]
    [StringLength(500, ErrorMessage = "Máximo de 500 caracteres.")]
    public string? Observacoes { get; set; }

    public List<ItemPedido> Itens { get; set; } = [];

    public List<Pagamento> Pagamentos { get; set; } = [];

    /// <summary>Fotos da arte, rascunhos e referências da cliente.</summary>
    public List<ArquivoPedido> Arquivos { get; set; } = [];

    /// <summary>Materiais do estoque usados neste pedido.</summary>
    public List<PedidoMaterial> Materiais { get; set; } = [];

    /// <summary>True depois que os materiais foram descontados do estoque (ao entrar "Em produção").</summary>
    public bool EstoqueBaixado { get; set; }

    // ---- Campos calculados (não vão para o banco) ----

    /// <summary>Soma dos itens (sem frete).</summary>
    /// <summary>Tempo que a produção levou de verdade (anotado pela Dani). Vazio = ainda não anotado.</summary>
    [Range(0, 1000000, ErrorMessage = "Tempo inválido.")]
    public int? TempoRealMinutos { get; set; }

    /// <summary>Tempo previsto pela ficha dos produtos (tempo da peça × quantidade).</summary>
    [NotMapped] public int TempoPrevistoMinutos => Itens.Sum(i => i.TempoPrevistoTotal);

    [NotMapped] public decimal ValorItens => Itens.Sum(i => i.Subtotal);

    /// <summary>Total do pedido = itens + frete.</summary>
    /// <summary>Taxa de urgência na entrega (0 = sem urgência). Guarda o valor cobrado na época.</summary>
    [Display(Name = "Taxa de urgência (R$)")]
    [Range(0.0, 100000.0, ErrorMessage = "Taxa de urgência inválida.")]
    public decimal TaxaUrgencia { get; set; }

    [NotMapped] public bool Urgente => TaxaUrgencia > 0;

    [NotMapped] public decimal ValorTotal => ValorItens + ValorFrete + TaxaUrgencia;

    [NotMapped] public decimal ValorPago => Pagamentos.Sum(p => p.Valor);

    [NotMapped] public decimal ValorRestante => Math.Max(0, ValorTotal - ValorPago);

    [NotMapped] public int QuantidadeItens => Itens.Sum(i => i.Quantidade);

    /// <summary>Quanto precisa estar pago para começar a produção, pela regra da condição.</summary>
    [NotMapped]
    public decimal EntradaNecessaria => CondicaoPagamento switch
    {
        CondicaoPagamento.Antecipado => ValorTotal,
        CondicaoPagamento.Metade => Math.Round(ValorTotal / 2, 2),
        _ => 0
    };

    [NotMapped] public bool PodeIniciarProducao => ValorPago >= EntradaNecessaria;

    /// <summary>Falta quanto para liberar a produção.</summary>
    [NotMapped] public decimal FaltaParaProduzir => Math.Max(0, EntradaNecessaria - ValorPago);

    /// <summary>
    /// Pedido antigo, cadastrado só para histórico (ex.: vendas dos meses anteriores ao sistema).
    /// Não mexe no estoque de hoje: os materiais já foram usados lá atrás.
    /// No relatório, o custo dos materiais dele é calculado pela ficha.
    /// </summary>
    [Display(Name = "Pedido antigo (só para histórico)")]
    public bool Historico { get; set; }

    /// <summary>
    /// Custo do pedido anotado fora do sistema (material, frete e taxas), vindo da planilha antiga.
    /// Só é usado quando o pedido não tem a lista de materiais: aí o relatório usa este valor como custo.
    /// </summary>
    [Display(Name = "Custo informado (R$)")]
    [Range(0.0, 1000000.0, ErrorMessage = "Custo inválido.")]
    public decimal? CustoInformado { get; set; }

    /// <summary>Etapas em que os materiais já foram usados (estoque deve estar baixado).</summary>
    [NotMapped]
    public bool UsaMateriais => Status is StatusPedido.EmProducao or StatusPedido.Pronto or StatusPedido.Entregue;

    /// <summary>True quando o pedido deve dar baixa no estoque de hoje (pedido antigo nunca dá).</summary>
    [NotMapped]
    public bool MexeNoEstoque => !Historico && UsaMateriais;

    [NotMapped] public bool EmAberto => Status is not (StatusPedido.Entregue or StatusPedido.Cancelado);

    [NotMapped] public bool Atrasado => EmAberto && DataEntrega.Date < DateTime.Today;

    [NotMapped] public int DiasParaEntrega => (DataEntrega.Date - DateTime.Today).Days;

    /// <summary>Texto curto com os itens. Ex.: "Planner Permanente + 2 itens".</summary>
    [NotMapped]
    public string Resumo => Itens.Count switch
    {
        0 => "(sem itens)",
        1 => Itens[0].Quantidade > 1 ? $"{Itens[0].Produto} × {Itens[0].Quantidade}" : Itens[0].Produto,
        _ => $"{Itens[0].Produto} + {Itens.Count - 1} {(Itens.Count == 2 ? "item" : "itens")}"
    };

    /// <summary>Endereço usado na entrega: o do pedido ou, se vazio, o do cliente.</summary>
    [NotMapped]
    public string? EnderecoFinal => !string.IsNullOrWhiteSpace(EnderecoEntrega) ? EnderecoEntrega : Cliente?.EnderecoCompleto;
}
