using System.ComponentModel.DataAnnotations;

namespace DaniGestao.Models;

/// <summary>O que foi feito (guardado como texto no banco: "Criou", "Alterou"...).</summary>
public enum AcaoRegistro
{
    [Display(Name = "Criou")] Criou = 0,
    [Display(Name = "Alterou")] Alterou = 1,
    [Display(Name = "Excluiu")] Excluiu = 2,
    [Display(Name = "Importou")] Importou = 3,
    [Display(Name = "Entrou no sistema")] Entrou = 4,
    [Display(Name = "Login recusado")] LoginRecusado = 5
}

public static class AcaoRegistroExtensions
{
    public static string Nome(this AcaoRegistro acao) => acao switch
    {
        AcaoRegistro.Criou => "Criou",
        AcaoRegistro.Alterou => "Alterou",
        AcaoRegistro.Excluiu => "Excluiu",
        AcaoRegistro.Importou => "Importou",
        AcaoRegistro.Entrou => "Entrou no sistema",
        AcaoRegistro.LoginRecusado => "Login recusado",
        _ => acao.ToString()
    };

    /// <summary>Classe de cor da etiqueta na tela.</summary>
    public static string Cor(this AcaoRegistro acao) => acao switch
    {
        AcaoRegistro.Criou => "acao-criou",
        AcaoRegistro.Alterou => "acao-alterou",
        AcaoRegistro.Excluiu => "acao-excluiu",
        AcaoRegistro.LoginRecusado => "acao-excluiu",
        _ => "acao-outra"
    };

    public static string Icone(this AcaoRegistro acao) => acao switch
    {
        AcaoRegistro.Criou => "bi-plus-circle",
        AcaoRegistro.Alterou => "bi-pencil",
        AcaoRegistro.Excluiu => "bi-trash3",
        AcaoRegistro.Importou => "bi-file-earmark-spreadsheet",
        AcaoRegistro.Entrou => "bi-box-arrow-in-right",
        AcaoRegistro.LoginRecusado => "bi-shield-exclamation",
        _ => "bi-dot"
    };
}

/// <summary>
/// Registro de alterações (auditoria): uma linha para cada coisa criada, alterada ou excluída no sistema.
/// É gravado SOZINHO pelo PapelariaContext a cada SaveChanges (veja Data/RegistroDeAlteracoes.cs),
/// então nenhuma tela precisa lembrar de registrar.
/// </summary>
public class RegistroAlteracao
{
    public int Id { get; set; }

    /// <summary>Quando aconteceu (data e hora do computador).</summary>
    public DateTime Data { get; set; } = DateTime.Now;

    /// <summary>Quem fez: o nome do usuário logado ("sistema" quando foi o próprio programa, ex.: backup automático).</summary>
    [StringLength(60)]
    public string Usuario { get; set; } = "";

    public AcaoRegistro Acao { get; set; }

    /// <summary>Tipo do que foi mexido: "Pedido", "Cliente", "Pagamento", "Material"...</summary>
    [StringLength(40)]
    public string Entidade { get; set; } = "";

    /// <summary>Id do que foi mexido (ex.: o nº do pedido).</summary>
    public int? EntidadeId { get; set; }

    /// <summary>Pedido relacionado, para mostrar o histórico na tela do pedido (pagamento, item, foto...).</summary>
    public int? PedidoId { get; set; }

    /// <summary>Frase curta: "Pedido nº 190", "Cliente Maya Lima", "Pagamento do pedido nº 190".</summary>
    [StringLength(150)]
    public string Descricao { get; set; } = "";

    /// <summary>O que mudou, campo por campo: "Prazo de entrega: 10/12/2026 → 12/12/2026 · Status: Pronto → Entregue".</summary>
    [StringLength(2000)]
    public string? Detalhe { get; set; }
}
