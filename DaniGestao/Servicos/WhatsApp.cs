namespace DaniGestao.Servicos;

/// <summary>Monta links do WhatsApp (api.whatsapp.com/send). Os textos das mensagens ficam em MensagensWhatsApp.</summary>
public static class WhatsApp
{
    /// <summary>Retorna o link do WhatsApp ou null se o telefone não for válido.</summary>
    public static string? Link(string? telefone, string? mensagem = null)
    {
        if (string.IsNullOrWhiteSpace(telefone)) return null;

        var digitos = new string(telefone.Where(char.IsDigit).ToArray());
        if (digitos.Length is 10 or 11) digitos = "55" + digitos; // DDD + número → coloca o 55 do Brasil
        if (digitos.Length < 12) return null;

        // Usa o endereço "longo" do WhatsApp (api.whatsapp.com/send) em vez do curto (wa.me):
        // o wa.me redireciona para este mesmo endereço e, nesse redirecionamento, estraga os emojis
        // (👑, 🎉 viravam "�" no computador). Indo direto, o texto chega certinho.
        var link = $"https://api.whatsapp.com/send?phone={digitos}";
        return string.IsNullOrWhiteSpace(mensagem) ? link : $"{link}&text={Uri.EscapeDataString(mensagem)}";
    }

    public static string PrimeiroNome(string nome) =>
        nome.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? nome;
}
