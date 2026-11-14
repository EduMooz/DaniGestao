using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DaniGestao.Models;

/// <summary>Cliente do atelier (substitui os contatos soltos no WhatsApp e no caderno).</summary>
public class Cliente
{
    public int Id { get; set; }

    [Display(Name = "Nome")]
    [Required(ErrorMessage = "Informe o nome do cliente.")]
    [StringLength(100, ErrorMessage = "O nome pode ter no máximo 100 caracteres.")]
    public string Nome { get; set; } = "";

    [Display(Name = "WhatsApp")]
    [Required(ErrorMessage = "Informe o WhatsApp do cliente.")]
    [StringLength(20, ErrorMessage = "Telefone muito longo.")]
    public string Telefone { get; set; } = "";

    [Display(Name = "CPF")]
    [Cpf]
    [StringLength(14, ErrorMessage = "CPF inválido.")]
    public string? Cpf { get; set; }

    [Display(Name = "E-mail")]
    [EmailAddress(ErrorMessage = "Digite um e-mail válido.")]
    [StringLength(120, ErrorMessage = "E-mail muito longo.")]
    public string? Email { get; set; }

    [Display(Name = "CEP")]
    [Cep]
    [StringLength(9, ErrorMessage = "CEP inválido.")]
    public string? Cep { get; set; }

    [Display(Name = "Endereço")]
    [StringLength(200, ErrorMessage = "Máximo de 200 caracteres.")]
    public string? Endereco { get; set; }

    [Display(Name = "Cidade")]
    [StringLength(60, ErrorMessage = "Cidade muito longa.")]
    public string? Cidade { get; set; }

    [Display(Name = "Aniversário")]
    [DataType(DataType.Date)]
    public DateTime? Aniversario { get; set; }

    /// <summary>Cliente frequente: pode pagar depois da entrega.</summary>
    [Display(Name = "Cliente recorrente (pode pagar depois)")]
    public bool Recorrente { get; set; }

    [Display(Name = "Observações")]
    [StringLength(500, ErrorMessage = "Máximo de 500 caracteres.")]
    public string? Observacoes { get; set; }

    public DateTime CadastradoEm { get; set; } = DateTime.Now;

    public List<Pedido> Pedidos { get; set; } = [];

    /// <summary>Endereço completo em uma linha (endereço + cidade).</summary>
    [NotMapped]
    public string? EnderecoCompleto
    {
        get
        {
            var partes = new[] { Endereco, Cidade, string.IsNullOrWhiteSpace(Cep) ? null : $"CEP {Cep}" }
                .Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();
            return partes.Length > 0 ? string.Join(" — ", partes) : null;
        }
    }
}
