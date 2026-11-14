using System.ComponentModel.DataAnnotations;

namespace DaniGestao.Models;

/// <summary>Um valor recebido de um pedido (entrada, restante, pagamento total...).</summary>
public class Pagamento
{
    public int Id { get; set; }

    public int PedidoId { get; set; }
    public Pedido? Pedido { get; set; }

    [Display(Name = "Data")]
    [DataType(DataType.Date)]
    public DateTime Data { get; set; } = DateTime.Today;

    [Display(Name = "Valor (R$)")]
    [Range(0.01, 1000000.0, ErrorMessage = "Informe um valor maior que zero.")]
    public decimal Valor { get; set; }

    [Display(Name = "Forma")]
    public FormaPagamento Forma { get; set; } = FormaPagamento.Pix;

    [Display(Name = "Observação")]
    [StringLength(150, ErrorMessage = "Máximo de 150 caracteres.")]
    public string? Observacao { get; set; }
}
