using DaniGestao.Models;

namespace DaniGestao.Tests;

/// <summary>
/// Precificação: as mesmas fórmulas da planilha da Dani.
/// Base usada em todos os testes: salário R$ 2.000, 22 dias × 8 h (10.560 min/mês),
/// custos fixos R$ 3.654,79, lucro 30% e tarifa bancária 15% (os valores padrão do sistema).
/// </summary>
public class PrecificacaoTests
{
    private static ParametrosPreco ParametrosDaDani() =>
        ParametrosPreco.De(new ConfiguracaoPrecificacao(), custosFixos: 3654.79m);

    [Fact]
    public void Valores_por_hora_e_por_minuto_seguem_a_planilha()
    {
        var p = ParametrosDaDani();

        Assert.Equal(176, p.HorasMes);                                // 22 dias × 8 h
        Assert.Equal(10560, p.MinutosMes);                            // 176 h × 60
        Assert.Equal(11.36m, Math.Round(p.MaoDeObraHora, 2));         // 2.000 ÷ 176
        Assert.Equal(0.189394m, Math.Round(p.MaoDeObraMinuto, 6));    // 2.000 ÷ 10.560
        Assert.Equal(20.77m, Math.Round(p.CustoFixoHora, 2));         // 3.654,79 ÷ 176
        Assert.Equal(0.346098m, Math.Round(p.CustoFixoMinuto, 6));    // 3.654,79 ÷ 10.560
    }

    [Fact]
    public void Uma_peca_de_60_minutos_com_48_50_de_material()
    {
        var r = ParametrosDaDani().Calcular(minutos: 60, percentualLucro: 30m, custoMateriais: 48.50m);

        Assert.Equal(11.36m, Math.Round(r.SalarioProporcional, 2));   // 60 × 0,189394
        Assert.Equal(20.77m, Math.Round(r.CustoFixoProporcional, 2)); // 60 × 0,346098
        Assert.Equal(80.63m, Math.Round(r.CustoTotal, 2));            // salário + fixo + materiais
        Assert.Equal(34.56m, Math.Round(r.Margem, 2));                // custo ÷ (1 − 0,30) − custo
        Assert.Equal(115.18m, Math.Round(r.PrecoFinal, 2));           // preço no Pix
        Assert.Equal(135.51m, Math.Round(r.PrecoSugerido, 2));        // preço final ÷ 0,85 (tarifa 15%)
    }

    [Fact]
    public void Lote_de_5_sacolinhas_divide_o_preco_por_peca()
    {
        // Exemplo da planilha: lote de 5 sacolinhas → R$ 135,51 ÷ 5 = R$ 27,10 cada
        var r = ParametrosDaDani().Calcular(minutos: 60, percentualLucro: 30m, custoMateriais: 48.50m, pecasPorLote: 5);

        Assert.Equal(5, r.PecasPorLote);
        Assert.Equal(27.10m, Math.Round(r.PrecoSugerido, 2));         // por unidade
        Assert.Equal(135.51m, Math.Round(r.PrecoSugeridoLote, 2));    // lote inteiro
        Assert.Equal(12.0, r.MinutosPorUnidade);                      // 60 min ÷ 5 peças
    }

    [Fact]
    public void Sem_lucro_e_sem_tarifa_o_preco_e_igual_ao_custo()
    {
        var cfg = new ConfiguracaoPrecificacao { PercentualCartao = 0m };
        var r = ParametrosPreco.De(cfg, 3654.79m).Calcular(60, percentualLucro: 0m, custoMateriais: 48.50m);

        Assert.Equal(0m, r.Margem);
        Assert.Equal(r.CustoTotal, r.PrecoFinal);
        Assert.Equal(r.CustoTotal, r.PrecoSugerido);
    }

    [Fact]
    public void Lucro_acima_de_95_por_cento_e_limitado_para_nao_dividir_por_zero()
    {
        // Com 100% de lucro a fórmula seria custo ÷ (1 − 1) = divisão por zero; o sistema limita em 95%
        var r = ParametrosDaDani().Calcular(60, percentualLucro: 100m, custoMateriais: 48.50m);

        Assert.Equal(Math.Round(r.CustoTotal * 20, 2), Math.Round(r.PrecoFinal, 2)); // custo ÷ 0,05 = custo × 20
    }

    [Fact]
    public void Configuracao_sem_horas_nao_quebra_o_calculo()
    {
        var cfg = new ConfiguracaoPrecificacao { DiasPorMes = 0 };
        var p = ParametrosPreco.De(cfg, 3654.79m);

        Assert.Equal(0m, p.MaoDeObraMinuto);
        Assert.Equal(48.50m, p.Calcular(60, 0m, 48.50m).CustoTotal); // sem horas no mês, sobra só o custo dos materiais
    }

    [Fact]
    public void Custo_do_material_na_ficha_usa_o_valor_com_frete()
    {
        var material = new Material { ValorUnitario = 0.10m, FretePorUnidade = 0.02m };
        var linhaDaFicha = new ProdutoMaterial { Material = material, Quantidade = 25 };

        Assert.Equal(0.12m, material.CustoUnitario);   // 0,10 + 0,02 de frete
        Assert.Equal(3.00m, linhaDaFicha.Custo);       // 25 × 0,12
    }

    [Theory]
    [InlineData(0, "0 min")]
    [InlineData(45, "45 min")]
    [InlineData(60, "1 h")]
    [InlineData(90, "1 h 30 min")]
    public void Tempo_aparece_em_horas_e_minutos(int minutos, string esperado) =>
        Assert.Equal(esperado, minutos.ComoTempo());
}
