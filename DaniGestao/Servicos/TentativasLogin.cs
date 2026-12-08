namespace DaniGestao.Servicos;

/// <summary>
/// Limite de tentativas de login: depois de 5 senhas erradas seguidas, o usuário fica bloqueado por 5 minutos.
/// Isso impede alguém de ficar "chutando" senhas até acertar.
/// Fica só na memória: fechar e abrir o programa zera a contagem (para o uso no computador da Dani é suficiente).
/// </summary>
public static class TentativasLogin
{
    public const int MaximoErros = 5;
    public static readonly TimeSpan TempoBloqueio = TimeSpan.FromMinutes(5);

    private static readonly Dictionary<string, (int Erros, DateTime? BloqueadoAte)> registro = new();
    private static readonly object trava = new();

    /// <summary>Se o login está bloqueado, devolve quanto tempo falta; senão, null.</summary>
    public static TimeSpan? Bloqueado(string login, DateTime? agora = null)
    {
        var hoje = agora ?? DateTime.Now;
        lock (trava)
        {
            if (registro.TryGetValue(login, out var r) && r.BloqueadoAte is { } ate && ate > hoje)
                return ate - hoje;
            return null;
        }
    }

    /// <summary>Anota uma senha errada. Na 5ª seguida, bloqueia. Devolve quantas tentativas ainda restam.</summary>
    public static int RegistrarErro(string login, DateTime? agora = null)
    {
        var hoje = agora ?? DateTime.Now;
        lock (trava)
        {
            registro.TryGetValue(login, out var r);
            if (r.BloqueadoAte is { } ate && ate <= hoje) r = (0, null); // bloqueio venceu: recomeça a contagem

            var erros = r.Erros + 1;
            registro[login] = erros >= MaximoErros ? (0, hoje + TempoBloqueio) : (erros, null);
            return erros >= MaximoErros ? 0 : MaximoErros - erros;
        }
    }

    /// <summary>Login certo: zera a contagem.</summary>
    public static void Limpar(string login)
    {
        lock (trava) registro.Remove(login);
    }
}
