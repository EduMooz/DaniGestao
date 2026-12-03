using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DaniGestao.Models;

/// <summary>Um produto dentro do pedido (o pedido pode ter vários).</summary>
public class ItemPedido
{
    public int Id { get; set; }

    public int PedidoId { get; set; }
    public Pedido? Pedido { get; set; }

    [Display(Name = "Produto")]
    [Required(ErrorMessage = "Informe o produto.")]
    [StringLength(120, ErrorMessage = "Máximo de 120 caracteres.")]
    public string Produto { get; set; } = "";

    /// <summary>Produto do catálogo escolhido (vazio quando foi digitado um produto fora do catálogo).</summary>
    public int? ProdutoId { get; set; }

    /// <summary>
    /// Tempo de produção de UMA unidade (cópia da ficha do produto quando o pedido foi salvo).
    /// Com casas decimais: num lote de 4 peças feito em 50 min, cada unidade leva 12,5 min.
    /// </summary>
    public double TempoPrevistoMinutos { get; set; }

    [Display(Name = "Qtd.")]
    [Range(1, 10000, ErrorMessage = "A quantidade deve ser de 1 a 10.000.")]
    public int Quantidade { get; set; } = 1;

    [Display(Name = "Personalização")]
    [StringLength(300, ErrorMessage = "Máximo de 300 caracteres na personalização.")]
    public string? Personalizacao { get; set; }

    [Display(Name = "Preço unitário (R$)")]
    [Range(0.0, 1000000.0, ErrorMessage = "Preço inválido.")]
    public decimal PrecoUnitario { get; set; }

    /// <summary>Adicionais deste item (ex.: nome em dourado +R$ 10). Já estão somados no PrecoUnitario.</summary>
    public List<ItemAdicional> Adicionais { get; set; } = [];

    /// <summary>Preço base digitado no formulário (sem adicionais). PrecoUnitario = PrecoBase + adicionais.</summary>
    [NotMapped]
    [Display(Name = "Preço base (R$)")]
    [Range(0.0, 1000000.0, ErrorMessage = "Preço inválido.")]
    public decimal PrecoBase { get; set; }

    [NotMapped] public decimal ValorAdicionais => Adicionais.Sum(a => a.Valor);

    /// <summary>Preço do produto sem os adicionais (calculado a partir do que está salvo).</summary>
    [NotMapped] public decimal PrecoSemAdicionais => PrecoUnitario - ValorAdicionais;

    [NotMapped] public decimal Subtotal => Quantidade * PrecoUnitario;

    [NotMapped] public int TempoPrevistoTotal => (int)Math.Round(Quantidade * TempoPrevistoMinutos);
}
