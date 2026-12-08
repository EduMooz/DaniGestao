using System.ComponentModel.DataAnnotations;

namespace DaniGestao.Models;

/// <summary>
/// Regras do atelier que a Dani pode mudar na tela "Configurações", sem precisar mexer no código nem reinstalar.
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
