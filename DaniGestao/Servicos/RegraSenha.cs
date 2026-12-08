namespace DaniGestao.Servicos;

/// <summary>
/// Regra de senha forte, usada na senha do login e na senha do backup:
/// pelo menos 8 caracteres, com pelo menos uma LETRA, um NÚMERO e um CARACTERE ESPECIAL (ex.: ! @ # $ % & * - _ .).
/// Misturar os três tipos aumenta muito as combinações possíveis e dificulta adivinhar a senha.
/// </summary>
public static class RegraSenha
{
    public const int TamanhoMinimo = 8;

    /// <summary>Texto da regra, para mostrar embaixo do campo.</summary>
    public const string Descricao = "Pelo menos 8 caracteres, com letra, número e um caractere especial (ex.: ! @ # $ % & * - _ .).";

    /// <summary>Devolve a mensagem de erro dizendo o que falta, ou null se a senha cumpre a regra.</summary>
    public static string? Validar(string? senha)
    {
        senha ??= "";
        var faltando = new List<string>();
        if (senha.Length < TamanhoMinimo) faltando.Add($"ter pelo menos {TamanhoMinimo} caracteres");
        if (!senha.Any(char.IsLetter)) faltando.Add("ter uma letra");
        if (!senha.Any(char.IsDigit)) faltando.Add("ter um número");
        if (!senha.Any(EhEspecial)) faltando.Add("ter um caractere especial (ex.: ! @ # $ %)");

        return faltando.Count == 0 ? null : "A senha precisa " + Juntar(faltando) + ".";
    }

    /// <summary>Caractere especial = qualquer coisa que não seja letra, número ou espaço (! @ # $ % & * - _ . ? etc.).</summary>
    public static bool EhEspecial(char c) => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c);

    /// <summary>"a", "a e b", "a, b e c".</summary>
    private static string Juntar(List<string> itens) =>
        itens.Count == 1 ? itens[0] : string.Join(", ", itens.Take(itens.Count - 1)) + " e " + itens[^1];
}
