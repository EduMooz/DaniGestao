using System.Globalization;
using DaniGestao.Data;
using DaniGestao.Servicos;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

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

// ---------- Login (cookie) ----------
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Conta/Login";
        options.AccessDeniedPath = "/Conta/Login";
        options.Cookie.Name = "DaniAdmin";
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();

// ---------- Backup (pasta escolhida: OneDrive, Google Drive, pendrive...) ----------
builder.Services.AddSingleton<BackupServico>();

// ---------- Mensagens prontas do WhatsApp (textos da tela "Mensagens") ----------
builder.Services.AddSingleton<MensagensWhatsApp>();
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

// ---------- Cria o banco na primeira execução ----------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PapelariaContext>();
    db.Database.EnsureCreated();
    DbInicializador.AtualizarEsquema(db); // colunas novas sem perder dados
    DbInicializador.Popular(db, app.Configuration);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Conta/Erro");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// Página inicial = Painel (se não estiver logada, vai para o login)
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Painel}/{action=Index}/{id?}");

app.Run();
