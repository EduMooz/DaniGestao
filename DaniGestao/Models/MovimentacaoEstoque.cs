using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DaniGestao.Models;

/// <summary>Motivo de uma movimentação de estoque.</summary>
public enum TipoMovimentacao
{
    [Display(Name = "Cadastro")] Cadastro = 0,           // quantidade inicial ao cadastrar o material
    [Display(Name = "Entrada")] Entrada = 1,             // compra / reposição (botão +)
    [Display(Name = "Saída")] Saida = 2,                 // uso avulso (botão −)
    [Display(Name = "Ajuste")] Ajuste = 3,               // correção da quantidade na edição do material
    [Display(Name = "Baixa de pedido")] BaixaPedido = 4, // pedido entrou "Em produção"
    [Display(Name = "Devolução de pedido")] DevolucaoPedido = 5, // pedido voltou/foi excluído/lista alterada
    [Display(Name = "Compra (só gasto)")] CompraSemEstoque = 6  // compra antiga ou de item sem controle: entra no relatório, não muda o estoque
}

public static class TipoMovimentacaoExtensions
{
    public static string Nome(this TipoMovimentacao tipo) => tipo switch
    {
        TipoMovimentacao.Cadastro => "Cadastro",
        TipoMovimentacao.Entrada => "Entrada",
        TipoMovimentacao.Saida => "Saída",
        TipoMovimentacao.Ajuste => "Ajuste",
        TipoMovimentacao.BaixaPedido => "Baixa de pedido",
        TipoMovimentacao.DevolucaoPedido => "Devolução de pedido",
        TipoMovimentacao.CompraSemEstoque => "Compra (só gasto)",
        _ => tipo.ToString()
    };

    public static string Icone(this TipoMovimentacao tipo) => tipo switch
    {
        TipoMovimentacao.Cadastro => "bi-plus-square",
        TipoMovimentacao.Entrada => "bi-box-arrow-in-down",
        TipoMovimentacao.Saida => "bi-box-arrow-up",
        TipoMovimentacao.Ajuste => "bi-sliders",
        TipoMovimentacao.BaixaPedido => "bi-bag-dash",
        TipoMovimentacao.DevolucaoPedido => "bi-arrow-counterclockwise",
        TipoMovimentacao.CompraSemEstoque => "bi-receipt",
        _ => "bi-circle"
    };

    public static string Css(this TipoMovimentacao tipo) => "mov-" + tipo.ToString().ToLowerInvariant();
}

/// <summary>Registro de cada entrada ou saída de um material (histórico do estoque).</summary>
public class MovimentacaoEstoque
{
    public int Id { get; set; }

    public int MaterialId { get; set; }
    public Material? Material { get; set; }

    public DateTime Data { get; set; } = DateTime.Now;

    public TipoMovimentacao Tipo { get; set; }

    /// <summary>Quantidade movimentada: positiva = entrou, negativa = saiu.</summary>
    public double Quantidade { get; set; }

    /// <summary>Quanto ficou no estoque depois desta movimentação.</summary>
    public double SaldoDepois { get; set; }

    /// <summary>Valor unitário do material no momento (para calcular valores no relatório).</summary>
    public decimal ValorUnitario { get; set; }

    /// <summary>Pedido relacionado (baixa/devolução). Só o número, sem vínculo, para não sumir se o pedido for excluído.</summary>
    public int? PedidoId { get; set; }

    [StringLength(200)]
    public string? Observacao { get; set; }

    /// <summary>Valor estimado da movimentação (quantidade × valor unitário).</summary>
    [NotMapped]
    public decimal Valor => Math.Round((decimal)Math.Abs(Quantidade) * ValorUnitario, 2);
}
