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

/// <summary>Funções de apoio para CPF e CEP.</summary>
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
