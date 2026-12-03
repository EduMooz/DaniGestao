using DaniGestao.Data;
using DaniGestao.Models;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Servicos;

/// <summary>Lê a configuração de precificação e os custos fixos do banco.</summary>
public static class PrecificacaoDados
{
    /// <summary>A configuração (cria com os valores padrão se ainda não existir, ex.: banco restaurado de um backup antigo).</summary>
    public static async Task<ConfiguracaoPrecificacao> ConfiguracaoAsync(PapelariaContext db)
    {
        var cfg = await db.ConfiguracoesPrecificacao.OrderBy(c => c.Id).FirstOrDefaultAsync();
        if (cfg is null)
        {
            cfg = new ConfiguracaoPrecificacao();
            db.ConfiguracoesPrecificacao.Add(cfg);
            await db.SaveChangesAsync();
        }
        return cfg;
    }

    /// <summary>Valores por hora/minuto usados no cálculo dos preços.</summary>
    public static async Task<ParametrosPreco> ParametrosAsync(PapelariaContext db)
    {
        var cfg = await ConfiguracaoAsync(db);
        // Soma em memória (o SQLite não soma decimal no banco)
        var custos = (await db.CustosFixos.Select(c => c.Valor).ToListAsync()).Sum();
        return ParametrosPreco.De(cfg, custos);
    }

    /// <summary>Custo dos materiais da ficha (os materiais precisam estar carregados).</summary>
    public static decimal CustoMateriais(Produto produto) => produto.Materiais.Sum(m => m.Custo);

    /// <summary>Cálculo completo do preço do produto (os materiais da ficha precisam estar carregados).</summary>
    public static CalculoPreco Calcular(ParametrosPreco parametros, Produto produto) =>
        parametros.Calcular(produto.TempoProducaoMinutos, produto.PercentualLucro, CustoMateriais(produto), produto.PecasPorLote);
}
