using System.Globalization;
using System.Text.RegularExpressions;
using DaniGestao.Data;
using DaniGestao.Models;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Servicos;

/// <summary>Uma mensagem que a Dani pode personalizar na tela "Mensagens".</summary>
public record TipoMensagem(string Chave, string Titulo, string Quando, string Icone, string TextoPadrao, bool DoPedido = true);

/// <summary>Uma variável que pode ser usada no texto, ex.: {nome}.</summary>
public record VariavelMensagem(string Nome, string Descricao, string Exemplo, bool SoPedido = true);

/// <summary>
/// Mensagens prontas do WhatsApp: pega o texto cadastrado pela Dani (ou o padrão) e troca as variáveis
/// ({nome}, {produtos}, {total}...) pelos dados do pedido ou do cliente.
/// Os textos ficam em memória e são relidos do banco quando a Dani salva a tela "Mensagens".
/// </summary>
public class MensagensWhatsApp(IServiceScopeFactory scopes, ConfiguracoesServico configuracoes)
{
    private static readonly CultureInfo PtBR = CultureInfo.GetCultureInfo("pt-BR");

    public static readonly IReadOnlyList<TipoMensagem> Tipos =
    [
        new("Orcamento", "Orçamento", "Pedido em \"Orçamento\" (aguardando confirmação/pagamento)", "bi-chat-dots",
            "Oi, {nome}! Aqui é a Dani, do Atelier de Papel. O orçamento do seu pedido ({produtos}) ficou em {total}.{frase_pagamento}"),
        new("ElaboracaoArte", "Elaboração de arte", "Pedido em \"Elaboração de arte\"", "bi-palette",
            "Oi, {nome}! Recebi seu pagamento, obrigada! Já estou criando a arte do seu pedido ({produtos}). Assim que ficar pronta te mando para aprovar."),
        new("EmProducao", "Em produção", "Pedido em \"Em produção\"", "bi-scissors",
            "Oi, {nome}! Seu pedido ({produtos}) já está em produção aqui no atelier. A previsão é {data_entrega}."),
        new("Pronto", "Pronto", "Pedido \"Pronto\" (avisar a cliente)", "bi-gift",
            "Oi, {nome}! Seu pedido ({produtos}) está pronto!{frase_falta_pagar}{frase_entrega}"),
        new("Entregue", "Entregue", "Pedido \"Entregue\" e pago (agradecimento)", "bi-heart",
            "Oi, {nome}! Obrigada pela compra. Espero que tenha amado! Se puder, me marca no Instagram."),
        new("Cobranca", "Entregue com pagamento pendente", "Pedido \"Entregue\" que ainda tem valor a receber (lembrete)", "bi-wallet2",
            "Oi, {nome}! Tudo bem? Passando para lembrar do pagamento do pedido ({produtos}): {falta_pagar}. Obrigada!"),
        new("OrcamentoPdf", "Envio do orçamento em PDF", "Botão do WhatsApp na tela do orçamento em PDF", "bi-file-earmark-pdf",
            "Oi, {nome}! Aqui é a Dani, do Atelier de Papel. Segue o orçamento do seu pedido nº {pedido} ({produtos}), no valor de {total}. Qualquer dúvida é só me chamar!"),
        new("Aniversario", "Aniversário", "No dia do aniversário da cliente (Painel e cadastro do cliente)", "bi-balloon-heart",
            "Oi, {nome}! Hoje é seu dia! 🎉 Eu, Dani, do Atelier de Papel, desejo um feliz aniversário, muita saúde e momentos lindos. Um beijo!",
            DoPedido: false)
    ];

    public static readonly IReadOnlyList<VariavelMensagem> Variaveis =
    [
        new("nome", "primeiro nome da cliente", "Ana", SoPedido: false),
        new("nome_completo", "nome completo da cliente", "Ana Paula Ribeiro", SoPedido: false),
        new("atelier", "nome do atelier", "Dani Daoud • Atelier de Papel", SoPedido: false),
        new("pedido", "número do pedido", "12"),
        new("produtos", "o que foi pedido", "Planner Permanente"),
        new("total", "valor total do pedido", "R$ 110,00"),
        new("falta_pagar", "quanto falta receber", "R$ 55,00"),
        new("data_entrega", "data de entrega", "28/11"),
        new("pix", "chave Pix (da tela Configurações)", "dani@email.com"),
        new("frase_pagamento", "frase sobre o pagamento conforme a condição (antecipado / 50%)", " Para começar, a entrada é de R$ 55,00 (50%) e o restante na entrega."),
        new("frase_falta_pagar", "\"Falta acertar R$ X.\" (só quando falta pagar)", " Falta acertar R$ 55,00."),
        new("frase_entrega", "frase de entrega ou de retirada no atelier", " Já pode retirar aqui no atelier. Qual o melhor dia e horário?")
    ];

    /// <summary>
    /// Etapas em que o WhatsApp pode abrir sozinho quando o pedido avança (a partir de "Em produção").
    /// Na etapa "Entregue", se ainda faltar pagar, abre a mensagem de cobrança.
    /// </summary>
    public static readonly IReadOnlySet<string> ChavesAutomaticas = new HashSet<string> { "EmProducao", "Pronto", "Entregue" };

    private readonly object trava = new();
    private Dictionary<string, MensagemWhatsApp>? salvas;

    public static TipoMensagem? Tipo(string chave) => Tipos.FirstOrDefault(t => t.Chave == chave);

    /// <summary>Texto atual da mensagem (o cadastrado pela Dani ou o padrão).</summary>
    public string Texto(string chave) =>
        Salvas().TryGetValue(chave, out var m) && !string.IsNullOrWhiteSpace(m.Texto) ? m.Texto : Tipo(chave)?.TextoPadrao ?? "";

    public bool Personalizada(string chave) => Salvas().TryGetValue(chave, out var m) && !string.IsNullOrWhiteSpace(m.Texto);

    /// <summary>True se o WhatsApp deve abrir sozinho quando o pedido entrar nesta etapa (padrão: sim).</summary>
    public bool AbreAutomatico(string chave) =>
        ChavesAutomaticas.Contains(chave) && (Salvas().TryGetValue(chave, out var m) ? m.AbrirAutomatico ?? true : true);

    /// <summary>
    /// Mensagem para abrir sozinha quando o pedido acaba de entrar na etapa atual.
    /// Null = esta etapa não abre sozinha (antes de "Em produção", ou a Dani desligou na tela Mensagens).
    /// </summary>
    public string? MensagemAutomatica(Pedido pedido)
    {
        var chave = pedido.Status switch
        {
            StatusPedido.EmProducao => "EmProducao",
            StatusPedido.Pronto => "Pronto",
            StatusPedido.Entregue => "Entregue",
            _ => null
        };
        return chave is not null && AbreAutomatico(chave) ? Pedido(pedido) : null;
    }

    /// <summary>Chamar depois de salvar a tela "Mensagens" (relê do banco na próxima mensagem).</summary>
    public void Recarregar()
    {
        lock (trava) salvas = null;
    }

    /// <summary>Linhas salvas na tela "Mensagens" (texto personalizado e/ou opção de abrir sozinho), em memória.</summary>
    private Dictionary<string, MensagemWhatsApp> Salvas()
    {
        lock (trava)
        {
            if (salvas is not null) return salvas;
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<PapelariaContext>();
            salvas = db.Mensagens.AsNoTracking().ToList().ToDictionary(m => m.Chave);
            return salvas;
        }
    }

    // ------------------------------------------------------------------ mensagens prontas

    /// <summary>Mensagem do botão do WhatsApp no pedido, de acordo com a etapa (e o pagamento, se já foi entregue).</summary>
    public string Pedido(Pedido pedido)
    {
        var chave = pedido.Status switch
        {
            StatusPedido.Orcamento => "Orcamento",
            StatusPedido.ElaboracaoArte => "ElaboracaoArte",
            StatusPedido.EmProducao => "EmProducao",
            StatusPedido.Pronto => "Pronto",
            StatusPedido.Entregue => pedido.ValorRestante > 0 ? "Cobranca" : "Entregue",
            _ => null
        };
        return chave is null ? $"Oi, {ValoresCliente(pedido.Cliente)["nome"]}!" : Preencher(Texto(chave), ValoresPedido(pedido));
    }

    /// <summary>Mensagem que acompanha o orçamento em PDF.</summary>
    public string OrcamentoPdf(Pedido pedido) => Preencher(Texto("OrcamentoPdf"), ValoresPedido(pedido));

    /// <summary>Mensagem de aniversário da cliente.</summary>
    public string Aniversario(Cliente cliente) => Preencher(Texto("Aniversario"), ValoresCliente(cliente));

    // ------------------------------------------------------------------ variáveis

    /// <summary>Coroa do selo de cliente fiel, colocada ao lado do nome nas mensagens.</summary>
    public const string Coroa = "\U0001F451"; // 👑

    /// <summary>
    /// {nome} e {nome_completo}. Para cliente fiel (marcada no cadastro ou com 3+ pedidos), o nome vai com a coroa: "Ana 👑".
    /// </summary>
    private Dictionary<string, string> ValoresCliente(Cliente? cliente)
    {
        var coroa = EhFiel(cliente) ? " " + Coroa : "";
        return new()
        {
            ["nome"] = PrimeiroNome(cliente?.Nome) + coroa,
            ["nome_completo"] = (cliente?.Nome ?? "").Trim() + coroa,
            ["atelier"] = configuracoes.Atual.NomeAtelier   // tela Configurações → Dados do atelier
        };
    }

    /// <summary>
    /// Cliente fiel? Se o sistema ainda não contou os pedidos dela, conta no banco agora
    /// (e guarda na própria cliente, para não contar de novo na mesma tela).
    /// Não confia na lista Pedidos: numa lista de pedidos, ela pode ter só alguns pedidos carregados.
    /// </summary>
    private bool EhFiel(Cliente? cliente)
    {
        if (cliente is null) return false;
        if (cliente.Recorrente) return true;
        if (cliente.QuantidadePedidos is null && cliente.Id > 0)
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<PapelariaContext>();
            cliente.QuantidadePedidos = db.Pedidos.Count(p =>
                p.ClienteId == cliente.Id && p.Status != StatusPedido.Orcamento && p.Status != StatusPedido.Cancelado);
        }
        return (cliente.QuantidadePedidos ?? 0) >= Cliente.PedidosParaSerFiel;
    }

    private Dictionary<string, string> ValoresPedido(Pedido p)
    {
        var valores = ValoresCliente(p.Cliente);
        valores["pedido"] = p.Id.ToString();
        valores["produtos"] = p.Resumo;
        valores["total"] = Real(p.ValorTotal);
        valores["falta_pagar"] = Real(p.ValorRestante);
        valores["data_entrega"] = p.DataEntrega.ToString("dd/MM", PtBR);
        valores["pix"] = configuracoes.Atual.ChavePix ?? "";
        valores["frase_pagamento"] = p.CondicaoPagamento switch
        {
            CondicaoPagamento.Antecipado => $" Como é personalizado, o pagamento é antecipado ({Real(p.FaltaParaProduzir)}) e a produção começa assim que eu receber.",
            CondicaoPagamento.Metade => $" Para começar, a entrada é de {Real(p.FaltaParaProduzir)} (50%) e o restante na entrega.",
            _ => ""
        };
        valores["frase_falta_pagar"] = p.ValorRestante > 0 ? $" Falta acertar {Real(p.ValorRestante)}." : "";
        valores["frase_entrega"] = p.FormaEntrega == FormaEntrega.Entrega
            ? " Vou combinar a entrega com você."
            : " Já pode retirar aqui no atelier. Qual o melhor dia e horário?";
        return valores;
    }

    /// <summary>Troca {variavel} pelo valor. Variável desconhecida fica como está (para a Dani perceber o erro).</summary>
    public static string Preencher(string modelo, IReadOnlyDictionary<string, string> valores) =>
        Regex.Replace(modelo, @"\{([a-zA-Z_]+)\}", m =>
            valores.TryGetValue(m.Groups[1].Value.ToLowerInvariant(), out var valor) ? valor : m.Value).Trim();

    private static string PrimeiroNome(string? nome) => WhatsApp.PrimeiroNome(nome ?? "");

    private static string Real(decimal valor) => valor.ToString("C", PtBR);
}
