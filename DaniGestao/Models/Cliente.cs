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

    /// <summary>
    /// CPF (pessoa) ou CNPJ (empresa), no mesmo campo: o sistema descobre qual é pelo tamanho.
    /// A coluna continua se chamando "Cpf" para não precisar renomear no banco.
    /// </summary>
    [Display(Name = "CPF / CNPJ")]
    [CpfOuCnpj]
    [StringLength(18, ErrorMessage = "CPF ou CNPJ muito longo.")]
    public string? Cpf { get; set; }

    /// <summary>"CPF", "CNPJ" ou null — para mostrar o nome certo na tela e no orçamento.</summary>
    [NotMapped]
    public string? TipoDocumento => Documentos.TipoDocumento(Cpf);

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

    /// <summary>
    /// Cliente fiel marcada à mão: pode pagar depois da entrega.
    /// (O nome da coluna continua "Recorrente" para não precisar mexer no banco; na tela aparece "Cliente fiel".)
    /// </summary>
    [Display(Name = "Cliente fiel (pode pagar depois)")]
    public bool Recorrente { get; set; }

    [Display(Name = "Observações")]
    [StringLength(500, ErrorMessage = "Máximo de 500 caracteres.")]
    public string? Observacoes { get; set; }

    public DateTime CadastradoEm { get; set; } = DateTime.Now;

    public List<Pedido> Pedidos { get; set; } = [];

    /// <summary>
    /// A partir de quantos pedidos a cliente ganha o selo de cliente fiel (a coroa).
    /// Vem da tela "Configurações" (o ConfiguracoesServico preenche ao abrir o programa e ao salvar). Padrão: 3.
    /// "static" = vale para todas as clientes; o EF não grava propriedades static no banco.
    /// </summary>
    public static int PedidosParaSerFiel { get; set; } = ConfiguracaoSistema.PadraoPedidosParaSerFiel;

    /// <summary>
    /// Quantidade de pedidos confirmados (sem orçamentos e cancelados), quando o sistema já contou no banco.
    /// Vazio = conta pela lista Pedidos (só vale quando os pedidos da cliente foram carregados).
    /// </summary>
    [NotMapped]
    public int? QuantidadePedidos { get; set; }

    /// <summary>
    /// Cliente fiel (selo da coroa 👑): marcada à mão no cadastro OU com pedidos confirmados suficientes
    /// (a quantidade da tela Configurações; padrão 3).
    /// </summary>
    [NotMapped]
    public bool Fiel => FielCom(PedidosParaSerFiel);

    /// <summary>Mesma regra do "Fiel", mas com a quantidade mínima informada (usado nos testes).</summary>
    public bool FielCom(int pedidosMinimos) => Recorrente ||
        (QuantidadePedidos ?? Pedidos.Count(p => p.Status is not (StatusPedido.Orcamento or StatusPedido.Cancelado))) >= pedidosMinimos;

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
