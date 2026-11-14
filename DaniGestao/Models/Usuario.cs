namespace DaniGestao.Models;

/// <summary>Usuário que acessa a área administrativa (a Dani).</summary>
public class Usuario
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
    public string Login { get; set; } = "";

    /// <summary>Senha guardada com hash PBKDF2 (nunca em texto puro).</summary>
    public string SenhaHash { get; set; } = "";
}
