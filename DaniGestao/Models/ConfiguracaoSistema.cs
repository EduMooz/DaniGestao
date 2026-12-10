using System.ComponentModel.DataAnnotations;

namespace DaniGestao.Models;

/// <summary>
/// Regras e dados do atelier que a Dani pode mudar na tela "Configurações", sem precisar mexer no código nem reinstalar.
/// (Os dados do atelier ficavam no appsettings.json; na primeira vez que o sistema abre, eles são copiados para cá.)
/// Fica numa tabela com UMA linha só. Os valores padrão são os que o sistema usava antes (fixos no código).
///
/// As regras de SEGURANÇA (tentativas de login, tempo de bloqueio, senha forte) ficam de fora de propósito:
/// se fossem editáveis, qualquer pessoa com acesso ao sistema poderia enfraquecê-las.
/// </summary>
public class ConfiguracaoSistema
{
    public const int PadraoPedidosParaSerFiel = 3;
    public const int PadraoValidadeOrcamentoDias = 7;
    public const int PadraoPrazoEntregaDias = 7;
    public const int PadraoDiasProximasEntregas = 7;
    public const int PadraoDiasAniversarios = 7;
    public const int PadraoDiasAvisoBackup = 3;
    public const int PadraoBackupsGuardados = 30;
    public const string PadraoNomeAtelier = "Meu atelier";

    public int Id { get; set; }

    // ---- Clientes e pedidos ----

    [Display(Name = "Pedidos para virar cliente fiel 👑")]
    [Range(1, 50, ErrorMessage = "Use um número de 1 a 50.")]
    public int PedidosParaSerFiel { get; set; } = PadraoPedidosParaSerFiel;

    [Display(Name = "Validade do orçamento (dias)")]
    [Range(1, 90, ErrorMessage = "Use um número de 1 a 90 dias.")]
    public int ValidadeOrcamentoDias { get; set; } = PadraoValidadeOrcamentoDias;

    [Display(Name = "Prazo de entrega sugerido no pedido novo (dias)")]
    [Range(1, 180, ErrorMessage = "Use um número de 1 a 180 dias.")]
    public int PrazoEntregaDias { get; set; } = PadraoPrazoEntregaDias;

    // ---- Painel e Agenda ----

    [Display(Name = "Próximas entregas na Agenda (dias)")]
    [Range(1, 60, ErrorMessage = "Use um número de 1 a 60 dias.")]
    public int DiasProximasEntregas { get; set; } = PadraoDiasProximasEntregas;

    [Display(Name = "Aniversários no Painel com antecedência de (dias)")]
    [Range(0, 60, ErrorMessage = "Use um número de 0 a 60 dias.")]
    public int DiasAniversarios { get; set; } = PadraoDiasAniversarios;

    // ---- Backup ----

    [Display(Name = "Avisar no Painel depois de quantos dias sem backup")]
    [Range(1, 30, ErrorMessage = "Use um número de 1 a 30 dias.")]
    public int DiasAvisoBackup { get; set; } = PadraoDiasAvisoBackup;

    [Display(Name = "Quantos backups guardar")]
    [Range(5, 365, ErrorMessage = "Use um número de 5 a 365.")]
    public int BackupsGuardados { get; set; } = PadraoBackupsGuardados;

    // ---- Dados do atelier (aparecem no orçamento em PDF e nas mensagens do WhatsApp) ----

    [Display(Name = "Nome do atelier")]
    [Required(ErrorMessage = "Informe o nome do atelier.")]
    [StringLength(80, ErrorMessage = "Máximo de 80 caracteres.")]
    public string NomeAtelier { get; set; } = PadraoNomeAtelier;

    [Display(Name = "WhatsApp do atelier")]
    [StringLength(20, ErrorMessage = "Máximo de 20 caracteres.")]
    [RegularExpression(@"^[\d\s()+\-]*$", ErrorMessage = "Use só números, espaços, parênteses, + e -.")]
    public string? WhatsAppAtelier { get; set; }

    [Display(Name = "Instagram")]
    [StringLength(40, ErrorMessage = "Máximo de 40 caracteres.")]
    public string? Instagram { get; set; }

    [Display(Name = "E-mail")]
    [StringLength(100, ErrorMessage = "Máximo de 100 caracteres.")]
    [EmailAddress(ErrorMessage = "E-mail inválido.")]
    public string? Email { get; set; }

    [Display(Name = "Cidade")]
    [StringLength(60, ErrorMessage = "Máximo de 60 caracteres.")]
    public string? Cidade { get; set; }

    [Display(Name = "Chave Pix")]
    [StringLength(80, ErrorMessage = "Máximo de 80 caracteres.")]
    public string? ChavePix { get; set; }

    /// <summary>True quando algum dado do atelier foi preenchido (além do nome padrão).</summary>
    public bool TemDadosDoAtelier =>
        (!string.IsNullOrWhiteSpace(NomeAtelier) && NomeAtelier != PadraoNomeAtelier) ||
        !string.IsNullOrWhiteSpace(WhatsAppAtelier) || !string.IsNullOrWhiteSpace(Instagram) ||
        !string.IsNullOrWhiteSpace(Email) || !string.IsNullOrWhiteSpace(Cidade) || !string.IsNullOrWhiteSpace(ChavePix);

    /// <summary>Copia os dados do atelier de outra configuração.</summary>
    public void CopiarAtelierDe(ConfiguracaoSistema outra)
    {
        NomeAtelier = string.IsNullOrWhiteSpace(outra.NomeAtelier) ? PadraoNomeAtelier : outra.NomeAtelier.Trim();
        WhatsAppAtelier = Limpar(outra.WhatsAppAtelier);
        Instagram = Limpar(outra.Instagram);
        Email = Limpar(outra.Email);
        Cidade = Limpar(outra.Cidade);
        ChavePix = Limpar(outra.ChavePix);
    }

    private static string? Limpar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    /// <summary>Cópia solta (sem ligação com o banco), para guardar no cache e usar nas telas.</summary>
    public ConfiguracaoSistema Copia() => (ConfiguracaoSistema)MemberwiseClone();

    /// <summary>Copia as regras de outra configuração (o Id fica o mesmo).</summary>
    public void CopiarRegrasDe(ConfiguracaoSistema outra)
    {
        PedidosParaSerFiel = outra.PedidosParaSerFiel;
        ValidadeOrcamentoDias = outra.ValidadeOrcamentoDias;
        PrazoEntregaDias = outra.PrazoEntregaDias;
        DiasProximasEntregas = outra.DiasProximasEntregas;
        DiasAniversarios = outra.DiasAniversarios;
        DiasAvisoBackup = outra.DiasAvisoBackup;
        BackupsGuardados = outra.BackupsGuardados;
    }
}
