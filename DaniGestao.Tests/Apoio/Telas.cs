using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.FileProviders;

namespace DaniGestao.Tests.Apoio;

/// <summary>
/// Ajuda a testar um controller (tela) sem abrir o sistema: dá a ele um "pedido HTTP" vazio
/// e um TempData (onde ficam as mensagens verde/vermelha/amarela do topo da tela).
/// </summary>
public static class Telas
{
    public static T Preparar<T>(T controller) where T : Controller
    {
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        controller.TempData = new TempDataDictionary(controller.HttpContext, new TempDataDeTeste());
        return controller;
    }

    /// <summary>Mensagem vermelha (Erro) que a tela deixou para mostrar, ou null.</summary>
    public static string? Erro(this Controller controller) => controller.TempData["Erro"] as string;

    /// <summary>Mensagem verde (Sucesso) que a tela deixou para mostrar, ou null.</summary>
    public static string? Sucesso(this Controller controller) => controller.TempData["Sucesso"] as string;

    /// <summary>TempData que não guarda nada entre requisições (no teste só existe uma).</summary>
    private sealed class TempDataDeTeste : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}

/// <summary>"Ambiente" de mentira: a pasta do sistema vira uma pasta temporária (onde ficariam as fotos dos pedidos).</summary>
public sealed class AmbienteDeTeste : IWebHostEnvironment
{
    public string ApplicationName { get; set; } = "DaniGestao";
    public string EnvironmentName { get; set; } = "Testes";
    public string ContentRootPath { get; set; } = Path.Combine(Path.GetTempPath(), "DaniGestao-testes");
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    public string WebRootPath { get; set; } = Path.Combine(Path.GetTempPath(), "DaniGestao-testes", "wwwroot");
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
}
