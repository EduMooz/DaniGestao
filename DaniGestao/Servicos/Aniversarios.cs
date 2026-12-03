namespace DaniGestao.Servicos;

/// <summary>Contas com a data de aniversário das clientes (usadas no Painel e na Agenda).</summary>
public static class Aniversarios
{
    /// <summary>
    /// Data do aniversário num ano. Quem nasceu em 29/02 faz aniversário em 28/02 nos anos que não são bissextos.
    /// </summary>
    public static DateTime NoAno(DateTime nascimento, int ano) =>
        new(ano, nascimento.Month, Math.Min(nascimento.Day, DateTime.DaysInMonth(ano, nascimento.Month)));

    /// <summary>Próximo aniversário a partir de hoje (hoje conta).</summary>
    public static DateTime Proximo(DateTime nascimento, DateTime hoje)
    {
        var data = NoAno(nascimento, hoje.Year);
        return data < hoje.Date ? NoAno(nascimento, hoje.Year + 1) : data;
    }
}
