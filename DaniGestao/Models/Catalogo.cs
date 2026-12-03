using System.ComponentModel.DataAnnotations;

namespace DaniGestao.Models;

/// <summary>
/// Produto do catálogo (ex.: Planner Permanente) com a ficha de custo (tempo + materiais) e o preço aplicado.
/// A Dani cadastra, edita e exclui.
/// </summary>
public class Produto
{
    public int Id { get; set; }

    [Display(Name = "Produto")]
    [Required(ErrorMessage = "Informe o nome do produto.")]
    [StringLength(120, ErrorMessage = "Máximo de 120 caracteres.")]
    public string Nome { get; set; } = "";

    [Display(Name = "Categoria")]
    [StringLength(50, ErrorMessage = "Máximo de 50 caracteres.")]
    public string? Categoria { get; set; }

    /// <summary>Preço de venda aplicado (no cartão). É o preço que entra no pedido.</summary>
    [Display(Name = "Preço de venda aplicado (R$)")]
    [Required(ErrorMessage = "Informe o preço de venda.")]
    [Range(0.0, 1000000.0, ErrorMessage = "Preço inválido.")]
    public decimal PrecoPadrao { get; set; }

    [Display(Name = "Descrição")]
    [StringLength(300, ErrorMessage = "Máximo de 300 caracteres.")]
    public string? Descricao { get; set; }

    /// <summary>Produtos inativos não aparecem no formulário do pedido (mas não somem do cadastro).</summary>
    [Display(Name = "Ativo (aparece no pedido)")]
    public bool Ativo { get; set; } = true;

    // ---- Ficha de custo (aba "Precificação de Produtos" da planilha) ----

    [Display(Name = "Tempo de produção (min)")]
    [Range(0, 100000, ErrorMessage = "Informe o tempo em minutos (0 a 100.000).")]
    public int TempoProducaoMinutos { get; set; }

    /// <summary>
    /// 1 = a ficha (tempo e materiais) é de UMA peça. Mais que 1 = a ficha é de um LOTE de peças iguais
    /// (ex.: 5 sacolinhas): o preço, os materiais e o tempo de cada unidade são divididos por esse número.
    /// </summary>
    [Display(Name = "Peças por lote")]
    [Range(1, 10000, ErrorMessage = "Informe de 1 a 10.000 peças.")]
    public int PecasPorLote { get; set; } = 1;

    [Display(Name = "% de lucro pretendido")]
    [Range(0.0, 95.0, ErrorMessage = "O lucro deve ser de 0% a 95%.")]
    public decimal PercentualLucro { get; set; } = 30m;

    /// <summary>Materiais usados em UMA peça (com a quantidade).</summary>
    public List<ProdutoMaterial> Materiais { get; set; } = [];
}

/// <summary>Adicional/incremento que pode ser somado a qualquer item (ex.: nome em dourado, embalagem para presente).</summary>
public class AdicionalCatalogo
{
    public int Id { get; set; }

    [Display(Name = "Adicional")]
    [Required(ErrorMessage = "Informe o nome do adicional.")]
    [StringLength(100, ErrorMessage = "Máximo de 100 caracteres.")]
    public string Nome { get; set; } = "";

    [Display(Name = "Valor (R$)")]
    [Required(ErrorMessage = "Informe o valor.")]
    [Range(0.0, 1000000.0, ErrorMessage = "Valor inválido.")]
    public decimal Valor { get; set; }

    [Display(Name = "Ativo (aparece no pedido)")]
    public bool Ativo { get; set; } = true;
}

/// <summary>Adicional aplicado a um item do pedido (cópia do nome e do valor no momento do pedido).</summary>
public class ItemAdicional
{
    public int Id { get; set; }

    public int ItemPedidoId { get; set; }
    public ItemPedido? ItemPedido { get; set; }

    [Required(ErrorMessage = "Descreva o adicional.")]
    [StringLength(100, ErrorMessage = "Máximo de 100 caracteres no adicional.")]
    public string Descricao { get; set; } = "";

    [Range(0.0, 1000000.0, ErrorMessage = "Valor do adicional inválido.")]
    public decimal Valor { get; set; }
}
