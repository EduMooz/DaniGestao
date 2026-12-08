using DaniGestao.Models;
using DaniGestao.Servicos;
using DaniGestao.Tests.Apoio;

namespace DaniGestao.Tests;

/// <summary>Links e mensagens do WhatsApp, formatação de telefone e leitura de títulos da planilha.</summary>
public class WhatsAppTests
{
    [Fact]
    public void Link_coloca_o_55_e_usa_o_endereco_que_preserva_emojis()
    {
        var link = WhatsApp.Link("(16) 99778-5142", "Oi!");

        Assert.Equal("https://api.whatsapp.com/send?phone=5516997785142&text=Oi%21", link);
    }

    [Fact]
    public void Coroa_vai_codificada_no_link()
    {
        var link = WhatsApp.Link("16997785142", "Ana " + MensagensWhatsApp.Coroa);

        Assert.EndsWith("text=Ana%20%F0%9F%91%91", link); // 👑 em UTF-8
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1234")]   // curto demais
    public void Telefone_invalido_nao_gera_link(string? telefone)
    {
        Assert.Null(WhatsApp.Link(telefone, "Oi"));
    }

    [Theory]
    [InlineData("16997785142", "(16) 99778-5142")]
    [InlineData("+55 16 99778-5142", "(16) 99778-5142")] // tira o +55
    [InlineData("1633334444", "(16) 3333-4444")]          // fixo
    [InlineData("", "")]
    public void Telefone_da_planilha_e_formatado(string entrada, string esperado)
    {
        Assert.Equal(esperado, ImportacaoPlanilha.FormatarTelefone(entrada));
    }

    [Theory]
    [InlineData("Nº do Pedido", "no do pedido")]
    [InlineData("  Aniversário   dela ", "aniversario dela")]
    [InlineData("PÓS-VENDA", "pos-venda")]
    public void Titulos_da_planilha_sao_comparados_sem_acento_e_maiuscula(string titulo, string esperado)
    {
        Assert.Equal(esperado, LeitorExcel.Normalizar(titulo));
    }

    [Fact]
    public void Mensagem_de_cliente_fiel_leva_a_coroa_no_nome()
    {
        using var banco = new BancoDeTeste();
        var pedido = Dados.NovoPedido(Dados.NovoCliente("Maya Lima", fiel: true), StatusPedido.EmProducao);

        var texto = banco.Mensagens.Pedido(pedido);

        Assert.StartsWith("Oi, Maya " + MensagensWhatsApp.Coroa + "!", texto);
    }

    [Fact]
    public void Mensagem_de_cliente_nova_nao_leva_coroa()
    {
        using var banco = new BancoDeTeste();
        var pedido = Dados.NovoPedido(Dados.NovoCliente("Maya Lima"), StatusPedido.EmProducao);

        Assert.DoesNotContain(MensagensWhatsApp.Coroa, banco.Mensagens.Pedido(pedido));
    }

    [Theory]
    [InlineData(StatusPedido.Orcamento, false)]       // antes de "Em produção" não abre sozinho
    [InlineData(StatusPedido.ElaboracaoArte, false)]
    [InlineData(StatusPedido.EmProducao, true)]
    [InlineData(StatusPedido.Pronto, true)]
    [InlineData(StatusPedido.Entregue, true)]
    public void WhatsApp_abre_sozinho_a_partir_de_em_producao(StatusPedido status, bool abre)
    {
        using var banco = new BancoDeTeste();
        var pedido = Dados.NovoPedido(Dados.NovoCliente(), status);

        Assert.Equal(abre, banco.Mensagens.MensagemAutomatica(pedido) is not null);
    }
}
