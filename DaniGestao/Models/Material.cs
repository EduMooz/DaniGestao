using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Globalization;

namespace DaniGestao.Models;

/// <summary>Como o material é medido (mesmas unidades da planilha da Dani: Un, cm e ml).</summary>
public enum TipoMedida
{
    [Display(Name = "Unidade (un)")] Unidade = 0,
    [Display(Name = "Centímetro (cm)")] Centimetro = 1,
    [Display(Name = "Mililitro (ml)")] Mililitro = 2
}

public static class TipoMedidaExtensions
{
    private static readonly CultureInfo PtBR = CultureInfo.GetCultureInfo("pt-BR");

    public static string Sigla(this TipoMedida tipo) => tipo switch
    {
        TipoMedida.Centimetro => "cm",
        TipoMedida.Mililitro => "ml",
        _ => "un"
    };

    public static string Nome(this TipoMedida tipo) => tipo switch
    {
        TipoMedida.Centimetro => "Centímetro",
        TipoMedida.Mililitro => "Mililitro",
        _ => "Unidade"
    };

    /// <summary>Ex.: "12 un", "10.000 cm", "500 ml".</summary>
    public static string Formatar(this TipoMedida tipo, double quantidade) =>
        $"{quantidade.ToString("#,0.###", PtBR)} {tipo.Sigla()}";
}

/// <summary>Material de produção em estoque (papelão, papel, ilhós, elástico, wire-o...).</summary>
public class Material
{
    public int Id { get; set; }

    [Display(Name = "Material")]
    [Required(ErrorMessage = "Informe o nome do material.")]
    [StringLength(100, ErrorMessage = "Máximo de 100 caracteres.")]
    public string Nome { get; set; } = "";

    [Display(Name = "Categoria")]
    [StringLength(50, ErrorMessage = "Máximo de 50 caracteres.")]
    public string? Categoria { get; set; }

    /// <summary>Unidade, centímetro ou mililitro.</summary>
    [Display(Name = "Unidade de medida")]
    public TipoMedida TipoMedida { get; set; } = TipoMedida.Unidade;

    /// <summary>
    /// False = item só de custo (ex.: impressão, embalagem média): entra na precificação,
    /// mas não tem quantidade em estoque, não dá baixa e não avisa "comprar".
    /// Nesse caso, QuantidadeAtual guarda a quantidade da compra (usada para calcular o valor por unidade).
    /// </summary>
    [Display(Name = "Controlar quantidade no estoque")]
    public bool ControlaEstoque { get; set; } = true;

    // Quantidades aceitam casas decimais (ex.: 2,5 cm)
    [Display(Name = "Quantidade")]
    [Required(ErrorMessage = "Informe a quantidade.")]
    [Range(0.0, 10000000.0, ErrorMessage = "A quantidade deve ser de 0 a 10.000.000.")]
    public double QuantidadeAtual { get; set; }

    [Display(Name = "Quantidade mínima")]
    [Required(ErrorMessage = "Informe a quantidade mínima.")]
    [Range(0.0, 10000000.0, ErrorMessage = "A quantidade deve ser de 0 a 10.000.000.")]
    public double QuantidadeMinima { get; set; }

    /// <summary>Preço de 1 un / 1 kg / 1 m. É o valor guardado no banco.</summary>
    [Display(Name = "Valor unitário (R$)")]
    [Required(ErrorMessage = "Informe o valor (0 se não souber).")]
    [Range(0.0, 1000000.0, ErrorMessage = "Valor inválido.")]
    public decimal ValorUnitario { get; set; }

    /// <summary>Frete pago na compra (opcional). É dividido pela quantidade e entra no custo de cada unidade.</summary>
    [Display(Name = "Frete da compra (R$)")]
    [Range(0.0, 100000.0, ErrorMessage = "Valor do frete inválido.")]
    public decimal? ValorFrete { get; set; }

    /// <summary>Parte do frete em cada unidade (frete ÷ quantidade na hora do cadastro/da mudança do frete).</summary>
    public decimal FretePorUnidade { get; set; }

    [Display(Name = "Observações")]
    [StringLength(300, ErrorMessage = "Máximo de 300 caracteres.")]
    public string? Observacoes { get; set; }

    public DateTime AtualizadoEm { get; set; } = DateTime.Now;

    // ---- Campos só do formulário (não vão para o banco) ----

    /// <summary>"unitario" = informa o valor unitário; "total" = informa o valor total e o sistema divide.</summary>
    [NotMapped]
    public string ModoPreco { get; set; } = "unitario";

    /// <summary>Data da compra no cadastro (vazio = hoje). Serve para cadastrar compras de meses anteriores.</summary>
    [NotMapped]
    [Display(Name = "Data da compra")]
    [DataType(DataType.Date)]
    public DateTime? DataCompra { get; set; }

    [NotMapped]
    [Display(Name = "Valor pago (R$)")]
    [Range(0.0, 10000000.0, ErrorMessage = "Valor inválido.")]
    public decimal? ValorTotalInformado { get; set; }

    // ---- Campos calculados ----

    /// <summary>True quando chegou na quantidade mínima (hora de comprar).</summary>
    [NotMapped]
    public bool EmFalta => ControlaEstoque && QuantidadeAtual <= QuantidadeMinima;

    /// <summary>Custo real de cada unidade = valor unitário + parte do frete.</summary>
    [NotMapped]
    public decimal CustoUnitario => ValorUnitario + FretePorUnidade;

    /// <summary>Valor total do material em estoque (quantidade × custo unitário, já com o frete).</summary>
    [NotMapped]
    public decimal ValorTotal => ControlaEstoque ? Math.Round((decimal)QuantidadeAtual * CustoUnitario, 2) : 0;

    /// <summary>True quando acabou (quantidade 0).</summary>
    [NotMapped]
    public bool Esgotado => ControlaEstoque && QuantidadeAtual <= 0;

    [NotMapped] public string Sigla => TipoMedida.Sigla();

    [NotMapped] public string QuantidadeTexto => TipoMedida.Formatar(QuantidadeAtual);

    [NotMapped] public string MinimaTexto => TipoMedida.Formatar(QuantidadeMinima);

    /// <summary>Valor unitário em reais; mostra 4 casas quando for fração de centavo (ex.: ilhós).</summary>
    [NotMapped]
    public string ValorUnitarioTexto => Moeda(ValorUnitario);

    /// <summary>Custo unitário (com frete) em reais.</summary>
    [NotMapped]
    public string CustoUnitarioTexto => Moeda(CustoUnitario);

    private static string Moeda(decimal valor) =>
        valor.ToString(decimal.Round(valor, 2) == valor ? "C2" : "C4", CultureInfo.GetCultureInfo("pt-BR"));
}

/// <summary>Material usado em um pedido (e a quantidade). Dá baixa no estoque quando o pedido entra em produção.</summary>
public class PedidoMaterial
{
    public int Id { get; set; }

    public int PedidoId { get; set; }
    public Pedido? Pedido { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Escolha o material.")]
    public int MaterialId { get; set; }
    public Material? Material { get; set; }

    [Range(0.001, 1000000.0, ErrorMessage = "Informe uma quantidade maior que 0.")]
    public double Quantidade { get; set; }

    /// <summary>
    /// True = material extra, escolhido à mão no pedido.
    /// False = veio da ficha de custo do produto (quantidade da ficha × quantidade do item) e é recalculado ao salvar.
    /// </summary>
    public bool Extra { get; set; } = true;
}
