using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Globalization;

namespace DaniGestao.Models;

/// <summary>
/// Configuração da precificação (uma linha só): salário desejado, horas de trabalho e percentuais.
/// Mesma base da planilha da Dani (aba "Custos Fixos").
/// </summary>
public class ConfiguracaoPrecificacao
{
    public int Id { get; set; }

    [Display(Name = "Salário mensal desejado (R$)")]
    [Range(0.0, 1000000.0, ErrorMessage = "Salário inválido.")]
    public decimal SalarioDesejado { get; set; } = 2000m;

    [Display(Name = "Dias trabalhados por mês")]
    [Range(1, 31, ErrorMessage = "Informe de 1 a 31 dias.")]
    public int DiasPorMes { get; set; } = 22;

    [Display(Name = "Horas trabalhadas por dia")]
    [Range(1, 24, ErrorMessage = "Informe de 1 a 24 horas.")]
    public int HorasPorDia { get; set; } = 8;

    /// <summary>% de lucro usado nos produtos novos (cada produto pode ter o seu).</summary>
    [Display(Name = "% de lucro pretendido (padrão)")]
    [Range(0.0, 95.0, ErrorMessage = "O lucro deve ser de 0% a 95%.")]
    public decimal PercentualLucroPadrao { get; set; } = 30m;

    /// <summary>
    /// Tarifa bancária cobrada sobre a venda. Na planilha: preço de venda aplicado = preço final ÷ 0,85 (15%),
    /// para que, depois da tarifa, sobre o preço final com lucro.
    /// (O nome no código continua PercentualCartao para não precisar renomear a coluna do banco.)
    /// </summary>
    [Display(Name = "Tarifa bancária (%)")]
    [Range(0.0, 95.0, ErrorMessage = "Informe de 0% a 95%.")]
    public decimal PercentualCartao { get; set; } = 15m;

    /// <summary>Valor cobrado quando a cliente pede urgência na entrega.</summary>
    [Display(Name = "Taxa de urgência (R$)")]
    [Range(0.0, 100000.0, ErrorMessage = "Taxa de urgência inválida.")]
    public decimal ValorTaxaUrgencia { get; set; } = 15m;

    /// <summary>True depois que os insumos da planilha foram carregados no banco (acontece uma vez só).</summary>
    public bool InsumosIniciaisCarregados { get; set; }
}

/// <summary>Um custo fixo mensal (DAS, Canva, telefone, salário...).</summary>
public class CustoFixo
{
    public int Id { get; set; }

    [Display(Name = "Descrição")]
    [Required(ErrorMessage = "Descreva o custo.")]
    [StringLength(100, ErrorMessage = "Máximo de 100 caracteres.")]
    public string Descricao { get; set; } = "";

    [Display(Name = "Valor mensal (R$)")]
    [Range(0.0, 1000000.0, ErrorMessage = "Valor inválido.")]
    public decimal Valor { get; set; }

    /// <summary>Anotação livre (ex.: "Assinatura até Jan/27").</summary>
    [Display(Name = "Observação")]
    [StringLength(100, ErrorMessage = "Máximo de 100 caracteres.")]
    public string? Observacao { get; set; }
}

/// <summary>Material da ficha de custo de um produto do catálogo (quantidade usada em UMA peça).</summary>
public class ProdutoMaterial
{
    public int Id { get; set; }

    public int ProdutoId { get; set; }
    public Produto? Produto { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Escolha o material.")]
    public int MaterialId { get; set; }
    public Material? Material { get; set; }

    [Range(0.0001, 1000000.0, ErrorMessage = "Informe a quantidade utilizada.")]
    public double Quantidade { get; set; }

    /// <summary>Custo deste material na peça (custo unitário × quantidade).</summary>
    [NotMapped]
    public decimal Custo => Material is null ? 0 : (decimal)Quantidade * Material.CustoUnitario;
}

/// <summary>Valores por hora e por minuto, calculados da configuração e dos custos fixos.</summary>
public class ParametrosPreco
{
    public decimal SalarioDesejado { get; init; }
    public decimal CustosFixos { get; init; }
    public int DiasPorMes { get; init; }
    public int HorasPorDia { get; init; }
    public decimal PercentualLucroPadrao { get; init; }
    public decimal PercentualCartao { get; init; }

    public int HorasMes => DiasPorMes * HorasPorDia;
    public int MinutosMes => HorasMes * 60;

    // =SEERRO(salário / (horas/mês × 60/60)) e =SEERRO(salário / (horas/mês × 60))
    public decimal MaoDeObraHora => HorasMes > 0 ? SalarioDesejado / HorasMes : 0;
    public decimal MaoDeObraMinuto => MinutosMes > 0 ? SalarioDesejado / MinutosMes : 0;

    // =SEERRO(custos fixos / (horas/mês × 60/60)) e =SEERRO(custos fixos / (horas/mês × 60))
    public decimal CustoFixoHora => HorasMes > 0 ? CustosFixos / HorasMes : 0;
    public decimal CustoFixoMinuto => MinutosMes > 0 ? CustosFixos / MinutosMes : 0;

    public static ParametrosPreco De(ConfiguracaoPrecificacao cfg, decimal custosFixos) => new()
    {
        SalarioDesejado = cfg.SalarioDesejado,
        CustosFixos = custosFixos,
        DiasPorMes = cfg.DiasPorMes,
        HorasPorDia = cfg.HorasPorDia,
        PercentualLucroPadrao = cfg.PercentualLucroPadrao,
        PercentualCartao = cfg.PercentualCartao
    };

    /// <summary>
    /// Calcula o preço (mesmas fórmulas da aba "Precificação de Produtos").
    /// Tempo e materiais são os da ficha: de UMA peça, ou do LOTE inteiro quando pecasPorLote &gt; 1.
    /// No lote, a conta é feita para o lote e o resultado é dividido pelo número de peças (preço por unidade),
    /// como a Dani faz na planilha (ex.: lote de 5 sacolinhas: R$ 135,51 ÷ 5 = R$ 27,10 cada).
    /// </summary>
    public CalculoPreco Calcular(int minutos, decimal percentualLucro, decimal custoMateriais, int pecasPorLote = 1)
    {
        var pecas = Math.Max(1, pecasPorLote);
        var resultadoLote = CalcularLote(minutos, percentualLucro, custoMateriais);
        if (pecas == 1) return resultadoLote;

        // Por unidade: cada valor do lote dividido pelo número de peças
        return new CalculoPreco
        {
            Minutos = minutos,
            PecasPorLote = pecas,
            SalarioProporcional = resultadoLote.SalarioProporcional / pecas,
            CustoFixoProporcional = resultadoLote.CustoFixoProporcional / pecas,
            CustoMateriais = resultadoLote.CustoMateriais / pecas,
            CustoTotal = resultadoLote.CustoTotal / pecas,
            PercentualLucro = percentualLucro,
            Margem = resultadoLote.Margem / pecas,
            PrecoFinal = resultadoLote.PrecoFinal / pecas,
            PrecoSugerido = resultadoLote.PrecoSugerido / pecas
        };
    }

    /// <summary>A conta da planilha para o que está na ficha (uma peça ou o lote inteiro).</summary>
    private CalculoPreco CalcularLote(int minutos, decimal percentualLucro, decimal custoMateriais)
    {
        var salario = minutos * MaoDeObraMinuto;           // tempo × mão de obra/minuto
        var fixo = minutos * CustoFixoMinuto;              // tempo × custo fixo/minuto
        var custo = salario + fixo + custoMateriais;       // custo total da peça
        var lucro = Math.Clamp(percentualLucro, 0m, 95m) / 100m;
        var margem = custo / (1 - lucro) - custo;          // =SEERRO((H6/(1-H9))-H6;0)
        var final = custo + margem;                        // preço final com lucro (Pix)
        var tarifa = Math.Clamp(PercentualCartao, 0m, 95m) / 100m;
        var venda = final / (1 - tarifa);                  // preço de venda aplicado = final ÷ 0,85 (tarifa bancária 15%)

        return new CalculoPreco
        {
            Minutos = minutos,
            SalarioProporcional = salario,
            CustoFixoProporcional = fixo,
            CustoMateriais = custoMateriais,
            CustoTotal = custo,
            PercentualLucro = percentualLucro,
            Margem = margem,
            PrecoFinal = final,
            PrecoSugerido = venda
        };
    }
}

/// <summary>Resultado do cálculo de preço. Os valores são sempre POR UNIDADE (no lote, já divididos).</summary>
public class CalculoPreco
{
    /// <summary>Tempo da ficha (da peça, ou do lote inteiro).</summary>
    public int Minutos { get; init; }

    /// <summary>1 = ficha de uma peça; mais que 1 = ficha de um lote com essa quantidade de peças iguais.</summary>
    public int PecasPorLote { get; init; } = 1;
    public decimal SalarioProporcional { get; init; }
    public decimal CustoFixoProporcional { get; init; }
    public decimal CustoMateriais { get; init; }
    public decimal CustoTotal { get; init; }
    public decimal PercentualLucro { get; init; }
    public decimal Margem { get; init; }

    /// <summary>Preço final com lucro (o preço no Pix).</summary>
    public decimal PrecoFinal { get; init; }

    /// <summary>Preço de venda sugerido = preço final ÷ (1 − tarifa bancária).</summary>
    public decimal PrecoSugerido { get; init; }

    // Totais do lote inteiro (iguais aos valores por unidade quando a ficha é de uma peça)
    public decimal CustoTotalLote => CustoTotal * PecasPorLote;
    public decimal PrecoFinalLote => PrecoFinal * PecasPorLote;
    public decimal PrecoSugeridoLote => PrecoSugerido * PecasPorLote;

    /// <summary>Tempo de produção de UMA unidade (no lote, o tempo do lote dividido pelas peças).</summary>
    public double MinutosPorUnidade => (double)Minutos / PecasPorLote;

    /// <summary>Markup real do preço aplicado: (preço aplicado ÷ custo) − 1.</summary>
    public decimal MarkupReal(decimal precoAplicado) => CustoTotal > 0 ? precoAplicado / CustoTotal - 1 : 0;
}

public static class TempoExtensions
{
    /// <summary>90 → "1 h 30 min"; 45 → "45 min"; 120 → "2 h".</summary>
    public static string ComoTempo(this int minutos)
    {
        if (minutos <= 0) return "0 min";
        var h = minutos / 60;
        var m = minutos % 60;
        return h == 0 ? $"{m} min" : m == 0 ? $"{h} h" : $"{h} h {m} min";
    }

    /// <summary>Valor com até 4 casas quando for fração de centavo (ex.: R$ 0,1894).</summary>
    public static string MoedaDetalhada(this decimal valor) =>
        decimal.Round(valor, 2) == decimal.Round(valor, 4)
            ? valor.ToString("C2", CultureInfo.GetCultureInfo("pt-BR"))
            : valor.ToString("C4", CultureInfo.GetCultureInfo("pt-BR"));
}
