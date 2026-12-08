using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DaniGestao.Models;

/// <summary>O que é a foto/arquivo anexado ao pedido.</summary>
public enum TipoArquivo
{
    [Display(Name = "Arte aprovada")] ArteAprovada = 0,
    [Display(Name = "Rascunho da arte")] Rascunho = 1,
    [Display(Name = "Referência da cliente")] Referencia = 2,
    [Display(Name = "Outro")] Outro = 3,
    [Display(Name = "Comprovante de pagamento")] Comprovante = 4,
    /// <summary>Foto do produto pronto/entregue: só aparece quando o pedido está "Entregue".</summary>
    [Display(Name = "Foto final")] FotoFinal = 5
}

public static class TipoArquivoExtensions
{
    public static string Nome(this TipoArquivo tipo) => tipo switch
    {
        TipoArquivo.ArteAprovada => "Arte aprovada",
        TipoArquivo.Rascunho => "Rascunho da arte",
        TipoArquivo.Referencia => "Referência da cliente",
        TipoArquivo.Comprovante => "Comprovante de pagamento",
        TipoArquivo.FotoFinal => "Foto final",
        _ => "Outro"
    };

    /// <summary>Tipos que são da arte (podem ser "aprovados" e virar a arte do orçamento).</summary>
    public static bool EhDaArte(this TipoArquivo tipo) =>
        tipo is TipoArquivo.ArteAprovada or TipoArquivo.Rascunho or TipoArquivo.Referencia or TipoArquivo.Outro;

    public static string Css(this TipoArquivo tipo) => "arq-" + tipo.ToString().ToLowerInvariant();
}

/// <summary>
/// Foto ou arquivo do pedido (arte aprovada, rascunho, referência...).
/// O arquivo fica na pasta "Arquivos/pedidos/{id}" do sistema (fora do wwwroot e fora do GitHub);
/// no banco fica só o registro.
/// </summary>
public class ArquivoPedido
{
    public int Id { get; set; }

    public int PedidoId { get; set; }
    public Pedido? Pedido { get; set; }

    /// <summary>Nome do arquivo salvo no disco (único, gerado pelo sistema).</summary>
    [StringLength(100)]
    public string NomeArquivo { get; set; } = "";

    /// <summary>Nome original do arquivo enviado.</summary>
    [StringLength(200)]
    public string NomeOriginal { get; set; } = "";

    [StringLength(100)]
    public string ContentType { get; set; } = "";

    public long Tamanho { get; set; }

    public TipoArquivo Tipo { get; set; } = TipoArquivo.Rascunho;

    [StringLength(200)]
    public string? Descricao { get; set; }

    public DateTime EnviadoEm { get; set; } = DateTime.Now;

    [NotMapped] public bool EhImagem => ContentType.StartsWith("image/");

    [NotMapped]
    public string TamanhoTexto => Tamanho >= 1024 * 1024
        ? $"{Tamanho / 1024d / 1024d:0.0} MB"
        : $"{Math.Max(1, Tamanho / 1024)} KB";
}

/// <summary>Dados para a galeria de fotos (partial _GaleriaArquivos): o pedido e os arquivos a mostrar.</summary>
public record GaleriaArquivos(int PedidoId, IReadOnlyList<ArquivoPedido> Arquivos);
