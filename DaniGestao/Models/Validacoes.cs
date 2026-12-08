using System.ComponentModel.DataAnnotations;

namespace DaniGestao.Models;

/// <summary>
/// Valida CPF (formato e dígitos verificadores). Campo vazio é aceito (CPF é opcional).
/// </summary>
public class CpfAttribute : ValidationAttribute
{
    public CpfAttribute() : base("CPF inválido. Confira os números.") { }

    public override bool IsValid(object? value)
    {
        if (value is not string texto || string.IsNullOrWhiteSpace(texto)) return true;
        return Documentos.CpfValido(texto);
    }
}

/// <summary>
/// Valida CPF ou CNPJ no mesmo campo: 11 números = CPF; 14 caracteres = CNPJ (inclusive o CNPJ alfanumérico,
/// com letras, emitido desde julho de 2026). Campo vazio é aceito (é opcional).
/// </summary>
public class CpfOuCnpjAttribute : ValidationAttribute
{
    public CpfOuCnpjAttribute() : base("CPF ou CNPJ inválido. Confira os números (CPF tem 11 números; CNPJ tem 14 caracteres).") { }

    public override bool IsValid(object? value)
    {
        if (value is not string texto || string.IsNullOrWhiteSpace(texto)) return true;
        return Documentos.CpfOuCnpjValido(texto);
    }
}

/// <summary>Valida CEP (8 números). Campo vazio é aceito.</summary>
public class CepAttribute : ValidationAttribute
{
    public CepAttribute() : base("CEP inválido. Use 8 números (ex.: 14000-000).") { }

    public override bool IsValid(object? value)
    {
        if (value is not string texto || string.IsNullOrWhiteSpace(texto)) return true;
        return Documentos.SoNumeros(texto).Length == 8;
    }
}

/// <summary>Funções de apoio para CPF, CNPJ e CEP.</summary>
public static class Documentos
{
    public static string SoNumeros(string? texto) =>
        new((texto ?? "").Where(char.IsDigit).ToArray());

    public static bool CpfValido(string cpf)
    {
        var n = SoNumeros(cpf);
        if (n.Length != 11 || n.Distinct().Count() == 1) return false; // ex.: 111.111.111-11

        int Digito(int quantidade)
        {
            var soma = 0;
            for (var i = 0; i < quantidade; i++)
                soma += (n[i] - '0') * (quantidade + 1 - i);
            var resto = soma % 11;
            return resto < 2 ? 0 : 11 - resto;
        }

        return Digito(9) == n[9] - '0' && Digito(10) == n[10] - '0';
    }

    /// <summary>
    /// Só letras e números, em maiúsculas ("12.abc.345/01de-35" → "12ABC34501DE35").
    /// O CNPJ alfanumérico pode ter letras; o CPF só números.
    /// </summary>
    public static string SoLetrasENumeros(string? texto) =>
        new((texto ?? "").Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    /// <summary>"CPF", "CNPJ" ou null, pelo tamanho: 11 números = CPF; 14 caracteres = CNPJ.</summary>
    public static string? TipoDocumento(string? documento)
    {
        var d = SoLetrasENumeros(documento);
        return d.Length == 11 && d.All(char.IsAsciiDigit) ? "CPF" : d.Length == 14 ? "CNPJ" : null;
    }

    public static bool CpfOuCnpjValido(string documento) => TipoDocumento(documento) switch
    {
        "CPF" => CpfValido(documento),
        "CNPJ" => CnpjValido(documento),
        _ => false
    };

    /// <summary>
    /// Valida o CNPJ pelo módulo 11 (regra da Receita Federal). Vale para o CNPJ numérico e o alfanumérico:
    /// cada caractere vale "código ASCII − 48" ("0" = 0 ... "9" = 9, "A" = 17 ... "Z" = 42).
    /// As 12 primeiras posições podem ter letras; os 2 dígitos verificadores são sempre números.
    /// </summary>
    public static bool CnpjValido(string cnpj)
    {
        var c = SoLetrasENumeros(cnpj);
        if (c.Length != 14 || !char.IsAsciiDigit(c[12]) || !char.IsAsciiDigit(c[13])) return false;
        if (c.Distinct().Count() == 1) return false; // ex.: 00.000.000/0000-00

        int Digito(int quantidade)
        {
            // Pesos de 2 a 9, da direita para a esquerda, recomeçando em 2 depois do 9
            var soma = 0;
            for (var i = 0; i < quantidade; i++)
            {
                var peso = 2 + (quantidade - 1 - i) % 8;
                soma += (c[i] - 48) * peso;
            }
            var resto = soma % 11;
            return resto < 2 ? 0 : 11 - resto;
        }

        return Digito(12) == c[12] - '0' && Digito(13) == c[13] - '0';
    }

    /// <summary>CPF → 000.000.000-00; CNPJ → 00.000.000/0000-00 (com letras em maiúsculas). Outro texto fica como veio.</summary>
    public static string? FormatarCpfOuCnpj(string? documento)
    {
        var d = SoLetrasENumeros(documento);
        return TipoDocumento(documento) switch
        {
            "CPF" => $"{d[..3]}.{d[3..6]}.{d[6..9]}-{d[9..]}",
            "CNPJ" => $"{d[..2]}.{d[2..5]}.{d[5..8]}/{d[8..12]}-{d[12..]}",
            _ => string.IsNullOrWhiteSpace(documento) ? null : documento.Trim()
        };
    }

    /// <summary>000.000.000-00</summary>
    public static string? FormatarCpf(string? cpf)
    {
        var n = SoNumeros(cpf);
        return n.Length == 11 ? $"{n[..3]}.{n[3..6]}.{n[6..9]}-{n[9..]}" : (string.IsNullOrWhiteSpace(cpf) ? null : cpf.Trim());
    }

    /// <summary>00000-000</summary>
    public static string? FormatarCep(string? cep)
    {
        var n = SoNumeros(cep);
        return n.Length == 8 ? $"{n[..5]}-{n[5..]}" : (string.IsNullOrWhiteSpace(cep) ? null : cep.Trim());
    }
}
