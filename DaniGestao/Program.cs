using System.Globalization;
using DaniGestao.Data;
using DaniGestao.Desktop;
using DaniGestao.Servicos;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

// ---------- Programa (janela própria) ou navegador ----------
// Padrão: abre como programa, numa janela. Com "--navegador" (perfil "Navegador" do Visual Studio), abre no navegador como antes.
var modoNavegador = args.Contains("--navegador");
Mutex? instanciaUnica = null;
if (!modoNavegador)
{
    // Uma cópia só aberta por vez
    instanciaUnica = new Mutex(true, @"Local\DaniGestao", out var primeiraInstancia);
    if (!primeiraInstancia)
    {
        JanelaPrincipal.AvisarJaAberto(); // já tem um aberto: não liga dois sistemas no mesmo banco
        return;
    }

    // Fora do Visual Studio (programa instalado): banco, fotos e backup.json ficam na pasta do programa,
    // mesmo quando aberto por um atalho
    if (Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") is null)
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);
}

var builder = WebApplication.CreateBuilder(args);

// Programa: o sistema roda numa porta livre, acessível só por este computador
if (!modoNavegador)
    builder.WebHost.UseUrls("http://127.0.0.1:0");

// ---------- MVC + mensagens de validação em português ----------
builder.Services.AddControllersWithViews(options =>
{
    // Protege todos os formulários (POST) contra CSRF
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());

    var mensagens = options.ModelBindingMessageProvider;
    mensagens.SetAttemptedValueIsInvalidAccessor((valor, campo) => $"O valor \"{valor}\" não é válido.");
    mensagens.SetValueMustBeANumberAccessor(campo => "Digite um número válido.");
    mensagens.SetValueMustNotBeNullAccessor(campo => "Preencha este campo.");
});

// ---------- Banco de dados (SQLite) ----------
builder.Services.AddDbContext<PapelariaContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Papelaria")));

// Dá ao banco o usuário logado da requisição, para o Registro de alterações saber QUEM fez cada mudança
builder.Services.AddHttpContextAccessor();

// ---------- Regras de negócio (serviços) ----------
// "Scoped": um por requisição, junto com o PapelariaContext da mesma requisição (tudo salvo no mesmo SaveChanges).
// O ASP.NET entrega os serviços prontos no construtor de quem pedir (injeção de dependência).
builder.Services.AddScoped<EstoqueServico>();
builder.Services.AddScoped<PedidoServico>();

// ---------- Login (cookie) ----------
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Conta/Login";
        options.AccessDeniedPath = "/Conta/Login";
        options.Cookie.Name = "DaniAdmin";
        // Login vale até 8 horas sem usar o sistema (cada uso renova o prazo).
        // Sem "Manter conectada", o login some ao fechar o programa.
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;                    // o JavaScript da página não consegue ler o cookie
        options.Cookie.SameSite = SameSiteMode.Strict;     // o cookie não vai junto em pedidos vindos de outros sites
    });
builder.Services.AddAuthorization();

// ---------- Backup (pasta escolhida: OneDrive, Google Drive, pendrive...) ----------
builder.Services.AddSingleton<BackupServico>();

// ---------- Mensagens prontas do WhatsApp (textos da tela "Mensagens") ----------
builder.Services.AddSingleton<MensagensWhatsApp>();

// ---------- Configurações (regras do atelier editáveis na tela "Configurações", com cache) ----------
builder.Services.AddSingleton<ConfiguracoesServico>();
builder.Services.AddHostedService<BackupAutomatico>(); // um backup automático por dia

var app = builder.Build();

// ---------- Cultura pt-BR (R$, datas dd/MM/aaaa, vírgula decimal) ----------
var ptBR = new CultureInfo("pt-BR");
CultureInfo.DefaultThreadCurrentCulture = ptBR;
CultureInfo.DefaultThreadCurrentUICulture = ptBR;
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(ptBR),
    SupportedCultures = [ptBR],
    SupportedUICultures = [ptBR]
});

// ---------- Cria ou atualiza o banco (Migrations do EF Core) ----------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PapelariaContext>();
    AtualizacaoBanco.Preparar(db);                    // aplica as migrations que faltam (veja Data/AtualizacaoBanco.cs)
    using (db.SemRegistro())                          // dados iniciais do próprio sistema não entram no Registro de alterações
        DbInicializador.Popular(db, app.Configuration);   // usuário inicial, precificação e insumos da planilha
    app.Services.GetRequiredService<ConfiguracoesServico>().Carregar(); // regras da tela Configurações (coroa, backup...)
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Conta/Erro");
    if (modoNavegador) app.UseHsts();
}

// No programa a conexão é interna (127.0.0.1), sem HTTPS
if (modoNavegador)
    app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// Página inicial = Painel (se não estiver logada, vai para o login)
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Painel}/{action=Index}/{id?}");

if (modoNavegador)
{
    app.Run();
    return;
}

// ---------- Programa: liga o sistema, abre a janela e desliga quando a janela fechar ----------
await app.StartAsync();
var endereco = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
JanelaPrincipal.Executar(endereco);
await app.StopAsync();
GC.KeepAlive(instanciaUnica); // mantém a trava de "uma cópia só" até o programa fechar
