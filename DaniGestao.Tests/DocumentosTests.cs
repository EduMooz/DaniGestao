using DaniGestao.Models;

namespace DaniGestao.Tests;

/// <summary>CPF ou CNPJ no mesmo campo: o sistema descobre qual é, valida e formata.</summary>
public class DocumentosTests
{
    [Theory]
    [InlineData("52998224725", "CPF")]
    [InlineData("529.982.247-25", "CPF")]
    [InlineData("11222333000181", "CNPJ")]
    [InlineData("11.222.333/0001-81", "CNPJ")]
    [InlineData("12.abc.345/01de-35", "CNPJ")]   // CNPJ alfanumérico (desde julho de 2026)
    [InlineData("1234", null)]
    [InlineData("", null)]
    public void Descobre_se_e_CPF_ou_CNPJ_pelo_tamanho(string documento, string? tipo)
    {
        Assert.Equal(tipo, Documentos.TipoDocumento(documento));
    }

    [Theory]
    [InlineData("529.982.247-25", true)]
    [InlineData("529.982.247-24", false)]       // dígito errado
    [InlineData("111.111.111-11", false)]       // todos iguais
    [InlineData("11.222.333/0001-81", true)]
    [InlineData("11.222.333/0001-80", false)]   // dígito errado
    [InlineData("00.000.000/0000-00", false)]   // todos iguais
    [InlineData("12.ABC.345/01DE-35", true)]    // exemplo oficial da Receita Federal (CNPJ alfanumérico)
    [InlineData("12.ABC.345/01DE-36", false)]
    [InlineData("12.ABC.345/01DE-3X", false)]   // os 2 últimos são sempre números
    [InlineData("123.456", false)]              // nem CPF nem CNPJ
    public void Valida_CPF_e_CNPJ_pelo_digito_verificador(string documento, bool valido)
    {
        Assert.Equal(valido, Documentos.CpfOuCnpjValido(documento));
    }

    [Theory]
    [InlineData("52998224725", "529.982.247-25")]
    [InlineData("11222333000181", "11.222.333/0001-81")]
    [InlineData("12abc34501de35", "12.ABC.345/01DE-35")]
    [InlineData("  ", null)]
    public void Formata_CPF_e_CNPJ(string entrada, string? esperado)
    {
        Assert.Equal(esperado, Documentos.FormatarCpfOuCnpj(entrada));
    }

    [Fact]
    public void Campo_do_cadastro_aceita_CPF_CNPJ_ou_vazio()
    {
        var validador = new CpfOuCnpjAttribute();

        Assert.True(validador.IsValid(null));                  // é opcional
        Assert.True(validador.IsValid("529.982.247-25"));
        Assert.True(validador.IsValid("11.222.333/0001-81"));
        Assert.False(validador.IsValid("11.222.333/0001-82"));
    }

    [Fact]
    public void Cliente_mostra_o_tipo_do_documento()
    {
        Assert.Equal("CNPJ", new Cliente { Nome = "Preciza Odontologia", Cpf = "11.222.333/0001-81" }.TipoDocumento);
        Assert.Equal("CPF", new Cliente { Nome = "Maya Lima", Cpf = "529.982.247-25" }.TipoDocumento);
    }
}
