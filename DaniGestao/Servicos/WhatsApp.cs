using System.Globalization;
using DaniGestao.Models;

namespace DaniGestao.Servicos;

/// <summary>Monta links do WhatsApp (wa.me) com mensagem pronta.</summary>
public static class WhatsApp
{
    private static readonly CultureInfo PtBR = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Retorna o link wa.me ou null se o telefone não for válido.</summary>
    public static string? Link(string? telefone, string? mensagem = null)
    {
        if (string.IsNullOrWhiteSpace(telefone)) return null;

        var digitos = new string(telefone.Where(char.IsDigit).ToArray());
        if (digitos.Length is 10 or 11) digitos = "55" + digitos; // DDD + número → coloca o 55 do Brasil
        if (digitos.Length < 12) return null;

        var link = $"https://wa.me/{digitos}";
        return string.IsNullOrWhiteSpace(mensagem) ? link : $"{link}?text={Uri.EscapeDataString(mensagem)}";
    }

    public static string PrimeiroNome(string nome) =>
        nome.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? nome;

    private static string Real(decimal valor) => valor.ToString("C", PtBR);

    /// <summary>Mensagem pronta de acordo com a etapa e o pagamento do pedido.</summary>
    public static string MensagemPedido(Pedido pedido)
    {
        var nome = PrimeiroNome(pedido.Cliente?.Nome ?? "");
        var itens = pedido.Resumo;

        switch (pedido.Status)
        {
            case StatusPedido.Orcamento:
                var pagamento = pedido.CondicaoPagamento switch
                {
                    CondicaoPagamento.Antecipado => $" Como é personalizado, o pagamento é antecipado ({Real(pedido.FaltaParaProduzir)}) e a produção começa assim que eu receber.",
                    CondicaoPagamento.Metade => $" Para começar, a entrada é de {Real(pedido.FaltaParaProduzir)} (50%) e o restante na entrega.",
                    _ => ""
                };
                return $"Oi, {nome}! Aqui é a Dani, do Atelier de Papel. O orçamento do seu pedido ({itens}) ficou em {Real(pedido.ValorTotal)}.{pagamento}";

            case StatusPedido.ElaboracaoArte:
                return $"Oi, {nome}! Recebi seu pagamento, obrigada! Já estou criando a arte do seu pedido ({itens}). Assim que ficar pronta te mando para aprovar.";

            case StatusPedido.EmProducao:
                return $"Oi, {nome}! Seu pedido ({itens}) já está em produção aqui no atelier. A previsão é {pedido.DataEntrega:dd/MM}.";

            case StatusPedido.Pronto:
                var restante = pedido.ValorRestante > 0 ? $" Falta acertar {Real(pedido.ValorRestante)}." : "";
                var entrega = pedido.FormaEntrega == FormaEntrega.Entrega
                    ? " Vou combinar a entrega com você."
                    : " Já pode retirar aqui no atelier. Qual o melhor dia e horário?";
                return $"Oi, {nome}! Seu pedido ({itens}) está pronto!{restante}{entrega}";

            case StatusPedido.Entregue:
                return pedido.ValorRestante > 0
                    ? $"Oi, {nome}! Tudo bem? Passando para lembrar do pagamento do pedido ({itens}): {Real(pedido.ValorRestante)}. Obrigada!"
                    : $"Oi, {nome}! Obrigada pela compra. Espero que tenha amado! Se puder, me marca no Instagram.";

            default:
                return $"Oi, {nome}! Aqui é a Dani, do Atelier de Papel.";
        }
    }
}
