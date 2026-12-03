using System.ComponentModel.DataAnnotations;

namespace DaniGestao.Models;

/// <summary>
/// Texto de uma mensagem pronta do WhatsApp, cadastrado pela Dani na tela "Mensagens".
/// Chave = qual mensagem é (ex.: "EmProducao", "Aniversario"). Sem linha no banco = usa o texto padrão.
/// Texto vazio = usa o texto padrão (a linha pode existir só para guardar a opção AbrirAutomatico).
/// </summary>
public class MensagemWhatsApp
{
    public int Id { get; set; }

    [Required]
    [StringLength(30)]
    public string Chave { get; set; } = "";

    [StringLength(1000, ErrorMessage = "Máximo de 1.000 caracteres por mensagem.")]
    public string Texto { get; set; } = "";

    /// <summary>
    /// Abrir o WhatsApp sozinho quando o pedido entra nesta etapa (só Em produção, Pronto e Entregue).
    /// Vazio (null) = usa o padrão do sistema, que é abrir.
    /// </summary>
    public bool? AbrirAutomatico { get; set; }
}
