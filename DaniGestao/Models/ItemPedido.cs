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

    [Display(Name = "Qtd.")]
    [Range(1, 10000, ErrorMessage = "A quantidade deve ser de 1 a 10.000.")]
    public int Quantidade { get; set; } = 1;

    [Display(Name = "Personalização")]
    [StringLength(300, ErrorMessage = "Máximo de 300 caracteres na personalização.")]
    public string? Personalizacao { get; set; }

    [Display(Name = "Preço unitário (R$)")]
    [Range(0.0, 1000000.0, ErrorMessage = "Preço inválido.")]
    public decimal PrecoUnitario { get; set; }

    [NotMapped] public decimal Subtotal => Quantidade * PrecoUnitario;
}
