using System.ComponentModel.DataAnnotations;

namespace DaniGestao.Models.ViewModels;

public class LoginViewModel
{
    [Display(Name = "Usuário")]
    [Required(ErrorMessage = "Informe o usuário.")]
    public string Login { get; set; } = "";

    [Display(Name = "Senha")]
    [Required(ErrorMessage = "Informe a senha.")]
    [DataType(DataType.Password)]
    public string Senha { get; set; } = "";

    [Display(Name = "Manter conectada neste computador")]
    public bool Lembrar { get; set; } = true;

    public string? ReturnUrl { get; set; }
}

public class AlterarSenhaViewModel
{
    [Display(Name = "Senha atual")]
    [Required(ErrorMessage = "Informe a senha atual.")]
    [DataType(DataType.Password)]
    public string SenhaAtual { get; set; } = "";

    [Display(Name = "Nova senha")]
    [Required(ErrorMessage = "Informe a nova senha.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "A nova senha precisa ter pelo menos 6 caracteres.")]
    [DataType(DataType.Password)]
    public string NovaSenha { get; set; } = "";

    [Display(Name = "Confirmar nova senha")]
    [Required(ErrorMessage = "Confirme a nova senha.")]
    [Compare(nameof(NovaSenha), ErrorMessage = "As senhas não são iguais.")]
    [DataType(DataType.Password)]
    public string ConfirmarSenha { get; set; } = "";
}

/// <summary>Dados da tela inicial (a "lousa digital").</summary>
public class PainelViewModel
{
    public string NomeUsuario { get; set; } = "";
    public List<Pedido> Atrasados { get; set; } = [];
    public List<Pedido> AguardandoPagamento { get; set; } = [];
    public List<Pedido> EmArte { get; set; } = [];
    public List<Pedido> EmProducao { get; set; } = [];
    public List<Pedido> Prontos { get; set; } = [];
    public List<Pedido> AReceber { get; set; } = [];
    public List<Material> MateriaisEmFalta { get; set; } = [];
    public Dictionary<StatusPedido, int> QuantidadePorStatus { get; set; } = new();
    public int TotalClientes { get; set; }
    public decimal ValorAReceber { get; set; }
    public decimal VendidoMes { get; set; }
    public decimal RecebidoMes { get; set; }
}
