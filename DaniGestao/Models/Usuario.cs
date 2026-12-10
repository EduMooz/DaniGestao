namespace DaniGestao.Models;

/// <summary>Usuário que acessa a área administrativa (a Dani).</summary>
public class Usuario
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
    public string Login { get; set; } = "";

    /// <summary>Senha guardada com hash PBKDF2 (nunca em texto puro).</summary>
    public string SenhaHash { get; set; } = "";

    /// <summary>
    /// Obriga a criar uma senha nova no próximo login (o resto do sistema só abre depois da troca).
    /// Ligado quando a usuária ainda usa a antiga senha inicial que ficava no appsettings.json.
    /// </summary>
    public bool TrocarSenha { get; set; }
}
