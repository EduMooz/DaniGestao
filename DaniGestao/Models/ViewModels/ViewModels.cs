using System.ComponentModel.DataAnnotations;
using DaniGestao.Servicos;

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

    /// <summary>Marcado: o login dura até 8 horas sem uso. Desmarcado: só até fechar o programa.</summary>
    [Display(Name = "Manter conectada (até 8 horas sem uso)")]
    public bool Lembrar { get; set; }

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
    [StringLength(100, MinimumLength = 8, ErrorMessage = "A nova senha precisa ter pelo menos 8 caracteres.")]
    [DataType(DataType.Password)]
    public string NovaSenha { get; set; } = "";

    [Display(Name = "Confirmar nova senha")]
    [Required(ErrorMessage = "Confirme a nova senha.")]
    [Compare(nameof(NovaSenha), ErrorMessage = "As senhas não são iguais.")]
    [DataType(DataType.Password)]
    public string ConfirmarSenha { get; set; } = "";
}

/// <summary>Primeiro acesso: cria o usuário da Dani num sistema novo (sem nenhum usuário).</summary>
public class PrimeiroAcessoViewModel
{
    [Display(Name = "Seu nome")]
    [Required(ErrorMessage = "Informe seu nome.")]
    [StringLength(60, ErrorMessage = "Máximo de 60 caracteres.")]
    public string Nome { get; set; } = "";

    [Display(Name = "Usuário (para entrar no sistema)")]
    [Required(ErrorMessage = "Escolha um usuário.")]
    [StringLength(30, MinimumLength = 3, ErrorMessage = "Use de 3 a 30 caracteres.")]
    [RegularExpression(@"^[A-Za-z0-9._-]+$", ErrorMessage = "Use só letras sem acento, números, ponto, hífen ou _ (sem espaços).")]
    public string Login { get; set; } = "";

    [Display(Name = "Senha")]
    [Required(ErrorMessage = "Crie uma senha.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "A senha precisa ter pelo menos 8 caracteres.")]
    [DataType(DataType.Password)]
    public string Senha { get; set; } = "";

    [Display(Name = "Confirmar senha")]
    [Required(ErrorMessage = "Confirme a senha.")]
    [Compare(nameof(Senha), ErrorMessage = "As senhas não são iguais.")]
    [DataType(DataType.Password)]
    public string ConfirmarSenha { get; set; } = "";
}

/// <summary>Conta de acesso na tela Configurações: nome que aparece no sistema e usuário do login.</summary>
public class ContaViewModel
{
    [Display(Name = "Seu nome")]
    [Required(ErrorMessage = "Informe seu nome.")]
    [StringLength(60, ErrorMessage = "Máximo de 60 caracteres.")]
    public string Nome { get; set; } = "";

    [Display(Name = "Usuário (para entrar no sistema)")]
    [Required(ErrorMessage = "Informe o usuário.")]
    [StringLength(30, MinimumLength = 3, ErrorMessage = "Use de 3 a 30 caracteres.")]
    [RegularExpression(@"^[A-Za-z0-9._-]+$", ErrorMessage = "Use só letras sem acento, números, ponto, hífen ou _ (sem espaços).")]
    public string Login { get; set; } = "";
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

    /// <summary>Aviso do backup (falhou / atrasado), ou null quando está em dia.</summary>
    public string? AvisoBackup { get; set; }

    /// <summary>Clientes que fazem aniversário hoje ou nos próximos 7 dias.</summary>
    public List<Aniversariante> Aniversariantes { get; set; } = [];
}

/// <summary>Cliente e a data do próximo aniversário.</summary>
public record Aniversariante(Cliente Cliente, DateTime Data)
{
    public int Dias => (Data.Date - DateTime.Today).Days;
    public bool Hoje => Dias == 0;
}

/// <summary>Dados do Relatório do mês.</summary>
public class RelatorioMensalViewModel
{
    public int Ano { get; set; }
    public int Mes { get; set; }
    public string NomeMes { get; set; } = "";
    public bool MesAtual { get; set; }

    // Vendas (pedidos confirmados = saíram do orçamento e não foram cancelados)
    public decimal Vendido { get; set; }
    public int QuantidadePedidos { get; set; }
    public decimal TicketMedio { get; set; }
    public int PedidosEntregues { get; set; }
    public int PedidosCancelados { get; set; }
    public int OrcamentosAbertos { get; set; }
    public int NovosClientes { get; set; }

    // Dinheiro
    public decimal Recebido { get; set; }
    public Dictionary<FormaPagamento, decimal> RecebidoPorForma { get; set; } = new();
    public decimal AReceberHoje { get; set; }

    // Materiais (pelo histórico do estoque)
    public decimal CustoMateriaisUsados { get; set; }
    /// <summary>Parte do custo que veio anotada na planilha antiga (pedidos importados sem lista de materiais).</summary>
    public decimal CustoInformadoPlanilha { get; set; }
    public decimal ComprasMateriais { get; set; }
    /// <summary>Fretes cobrados das clientes no mês (estão dentro do "Vendido", mas não são ganho).</summary>
    public decimal FretesCobrados { get; set; }
    public decimal SobraEstimada => Vendido - FretesCobrados - CustoMateriaisUsados;

    // Rankings
    public List<LinhaRanking> TopProdutos { get; set; } = [];
    public List<LinhaRanking> TopClientes { get; set; } = [];
    public List<LinhaRanking> MateriaisMaisUsados { get; set; } = [];

    // Horas de produção (pedidos com ENTREGA no mês)
    public int CapacidadeMinutos { get; set; }
    public int PrevistoMinutos { get; set; }
    public List<LinhaTempo> PedidosComTempo { get; set; } = [];
    public int PrevistoComTempoMinutos => PedidosComTempo.Sum(p => p.Previsto);
    public int RealComTempoMinutos => PedidosComTempo.Sum(p => p.Real);

    // Gráfico dos últimos 6 meses
    public List<string> SerieMeses { get; set; } = [];
    public List<decimal> SerieVendido { get; set; } = [];
    public List<decimal> SerieRecebido { get; set; } = [];
}

/// <summary>Pedido com o tempo real anotado (para comparar com o previsto).</summary>
public class LinhaTempo
{
    public int PedidoId { get; set; }
    public string Cliente { get; set; } = "";
    public int Previsto { get; set; }
    public int Real { get; set; }
    public double? Diferenca => Previsto > 0 ? (Real - Previsto) * 100.0 / Previsto : null;
}

/// <summary>Uma linha de ranking (produto, cliente ou material).</summary>
public class LinhaRanking
{
    public string Nome { get; set; } = "";
    public string Detalhe { get; set; } = "";
    public decimal Valor { get; set; }
}

/// <summary>Dados da Agenda de entregas (calendário do mês).</summary>
public class AgendaViewModel
{
    public int Ano { get; set; }
    public int Mes { get; set; }
    public string NomeMes { get; set; } = "";
    public bool MostrarEntregues { get; set; }

    /// <summary>Dias que aparecem no calendário (inclui o fim do mês anterior e o começo do próximo).</summary>
    public List<DateTime> Dias { get; set; } = [];

    public Dictionary<DateTime, List<Pedido>> PedidosPorDia { get; set; } = new();

    /// <summary>Aniversários que caem em cada dia do calendário.</summary>
    public Dictionary<DateTime, List<Cliente>> AniversariosPorDia { get; set; } = new();

    public bool MostrarAniversarios { get; set; }

    /// <summary>Aniversariantes do mês mostrado (lista ao lado).</summary>
    public List<Aniversariante> AniversariosDoMes { get; set; } = [];

    /// <summary>Pedidos em aberto com entrega nos próximos 7 dias (lista ao lado).</summary>
    public List<Pedido> ProximosDias { get; set; } = [];

    public int TotalNoMes { get; set; }
}

/// <summary>Tela de backup.</summary>
public class BackupViewModel
{
    public ConfiguracaoBackup Configuracao { get; set; } = new();
    public string PastaAtual { get; set; } = "";
    public bool UsandoPadrao { get; set; }
    public List<ArquivoBackup> Backups { get; set; } = [];
    public List<SugestaoPasta> Sugestoes { get; set; } = [];
    public string? Aviso { get; set; }
}

/// <summary>Tela de precificação (custos fixos e horas de trabalho).</summary>
public class PrecificacaoViewModel
{
    public ConfiguracaoPrecificacao Configuracao { get; set; } = new();
    public List<CustoFixo> CustosFixos { get; set; } = [];
    public ParametrosPreco Parametros { get; set; } = new();
    public int ProdutosAbaixoDoSugerido { get; set; }
}
