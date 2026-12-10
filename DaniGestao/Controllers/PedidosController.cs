using System.Globalization;
using DaniGestao.Data;
using DaniGestao.Models;
using DaniGestao.Servicos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Controllers;

/// <summary>
/// Tela de pedidos: lista, formulário, andamento, orçamento, fotos e pagamentos.
/// As regras de negócio (montar o pedido, pagamento, etapas, estoque, exclusão) ficam no PedidoServico e no EstoqueServico;
/// aqui a tela recebe o formulário, chama o serviço e decide qual mensagem mostrar e para onde ir.
/// </summary>
public class PedidosController(PapelariaContext db, IConfiguration config, IWebHostEnvironment env,
                               PedidoServico pedidos, EstoqueServico estoque) : BaseController
{
    private const string CamposEditaveis =
        "ClienteId,DataPedido,DataEntrega,FormaEntrega,EnderecoEntrega,ValorFrete,TaxaUrgencia,CondicaoPagamento,Status,Observacoes,Historico,Itens,Materiais";

    private static readonly CultureInfo PtBR = CultureInfo.GetCultureInfo("pt-BR");
    private static string Real(decimal valor) => valor.ToString("C", PtBR);

    // ==========================================================
    // Lista
    // ==========================================================

    // GET /Pedidos?filtro=abertos&busca=planner&ordem=nome-az&prazoDe=2026-12-01&prazoAte=2026-12-07&entrega=Entrega&situacao=naoentregue&pagamento=naopago
    // filtro (aba): "abertos" (padrão), "atrasados", "areceber", "todos" ou o nome de um status (ex.: "Pronto")
    // ordem e filtros do painel "Ordenar e filtrar": ver Servicos/FiltroPedidos.cs
    public async Task<IActionResult> Index(string? filtro, string? busca, FiltrosPedidos filtros)
    {
        var abaEscolhida = filtro;
        filtro = FiltroPedidos.AbaEfetiva(filtro, filtros);

        // Busca pelo número do pedido ("190", "#190", "nº 190" ou "pedido 190"): abre o pedido direto,
        // em qualquer etapa (não depende da aba escolhida)
        var buscaNumero = string.IsNullOrWhiteSpace(busca) ? null
            : System.Text.RegularExpressions.Regex.Match(busca, @"^\s*(?:#|n[º°o]\.?|pedido)?\s*(\d{1,9})\s*$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (buscaNumero is { Success: true } && int.TryParse(buscaNumero.Groups[1].Value, out var numero))
        {
            if (await db.Pedidos.AnyAsync(p => p.Id == numero))
                return RedirectToAction(nameof(Detalhes), new { id = numero });
            Aviso($"Não existe pedido nº {numero}. Procurando \"{busca!.Trim()}\" no nome da cliente e nos produtos.");
        }

        var consulta = db.Pedidos
            .Include(p => p.Cliente)
            .Include(p => p.Itens)
            .Include(p => p.Pagamentos)
            .AsSplitQuery()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim().ToLower();
            consulta = consulta.Where(p =>
                p.Cliente!.Nome.ToLower().Contains(termo) ||
                p.Itens.Any(i => i.Produto.ToLower().Contains(termo) ||
                                 (i.Personalizacao != null && i.Personalizacao.ToLower().Contains(termo))) ||
                (p.Observacoes != null && p.Observacoes.ToLower().Contains(termo)));
        }

        var hoje = DateTime.Today;
        consulta = filtro switch
        {
            "todos" => consulta,
            "areceber" => consulta.Where(p => p.Status != StatusPedido.Cancelado),
            "atrasados" => consulta.Where(p =>
                p.Status != StatusPedido.Entregue && p.Status != StatusPedido.Cancelado && p.DataEntrega < hoje),
            "abertos" => consulta.Where(p =>
                p.Status != StatusPedido.Entregue && p.Status != StatusPedido.Cancelado),
            _ when Enum.TryParse<StatusPedido>(filtro, out var status) => consulta.Where(p => p.Status == status),
            _ => consulta
        };

        // Em aberto: o que vence primeiro aparece primeiro. Finalizados: os mais recentes primeiro.
        var finalizados = filtro is nameof(StatusPedido.Entregue) or nameof(StatusPedido.Cancelado) or "todos";
        consulta = finalizados
            ? consulta.OrderByDescending(p => p.DataEntrega)
            : consulta.OrderBy(p => p.DataEntrega);

        var pedidos = await consulta.ToListAsync();

        // "A receber" depende de valores calculados (soma dos itens e pagamentos), então filtra em memória
        if (filtro == "areceber")
            pedidos = pedidos.Where(p => p.ValorRestante > 0 && p.Status != StatusPedido.Orcamento).ToList();

        // Painel "Ordenar e filtrar": prazo, entrega/retirada, entregue ou não, pagamento e a ordem da lista
        pedidos = FiltroPedidos.Aplicar(pedidos, filtros);

        ViewBag.Filtro = filtro;
        ViewBag.AbaEscolhida = string.IsNullOrWhiteSpace(abaEscolhida) ? null : filtro;
        ViewBag.Busca = busca;
        ViewBag.Filtros = filtros;
        return View(pedidos);
    }

    public async Task<IActionResult> Detalhes(int id)
    {
        var pedido = await pedidos.CarregarAsync(id);
        if (pedido is null) return NotFound();
        await pedidos.ContarPedidosDaClienteAsync(pedido);

        // Registro de alterações deste pedido (o que mudou, quando e quem), do mais recente para o mais antigo
        ViewBag.Registros = await db.RegistrosAlteracao.AsNoTracking()
            .Where(r => r.PedidoId == id)
            .OrderByDescending(r => r.Data).ThenByDescending(r => r.Id)
            .Take(100)
            .ToListAsync();
        return View(pedido);
    }

    // ==========================================================
    // Novo / Editar
    // ==========================================================

    [HttpGet]
    public async Task<IActionResult> Novo(int? clienteId, [FromServices] ConfiguracoesServico configuracoes)
    {
        await CarregarClientes();
        // Prazo sugerido: hoje + os dias da tela Configurações (padrão 7)
        var pedido = new Pedido { ClienteId = clienteId ?? 0, DataEntrega = DateTime.Today.AddDays(configuracoes.Atual.PrazoEntregaDias) };
        pedido.Itens.Add(new ItemPedido());
        return View("Form", pedido);
    }

    [HttpPost]
    public async Task<IActionResult> Novo(
        [Bind(CamposEditaveis)] Pedido pedido,
        decimal? pagamentoValor,
        FormaPagamento pagamentoForma = FormaPagamento.Pix)
    {
        var cliente = await PrepararEValidar(pedido);

        if (pagamentoValor < 0)
            ModelState.AddModelError(string.Empty, "O valor recebido não pode ser negativo.");
        else if (pagamentoValor > pedido.ValorTotal)
            ModelState.AddModelError(string.Empty, $"O valor recebido ({Real(pagamentoValor.Value)}) é maior que o total do pedido ({Real(pedido.ValorTotal)}).");

        // Cliente que não é fiel só pode começar em "Em produção" (ou depois) com o pagamento recebido
        // (pedido antigo é só registro: a regra não vale)
        if (cliente is not null && !pedido.Historico &&
            PedidoServico.ErroStatusSemPagamento(pedido, cliente, pagamentoValor ?? 0) is { } erroPagamento)
            ModelState.AddModelError(nameof(Pedido.Status), erroPagamento);

        // Se já vai começar "Em produção" (ou depois), precisa ter material no estoque (pedido antigo não confere)
        if (pedido.MexeNoEstoque)
            foreach (var falta in await estoque.VerificarFaltasAsync(pedido.Materiais))
                ModelState.AddModelError(string.Empty, $"Estoque insuficiente — {falta}");

        if (!ModelState.IsValid || cliente is null)
        {
            ViewBag.PagamentoValor = pagamentoValor;
            ViewBag.PagamentoForma = pagamentoForma;
            await CarregarClientes();
            return View("Form", pedido);
        }

        await pedidos.SalvarNovoAsync(pedido, pagamentoValor, pagamentoForma);

        Sucesso($"Pedido #{pedido.Id} registrado!" +
                (pedido.EstoqueBaixado ? " Materiais baixados do estoque." :
                 pedido.Historico ? " Pedido antigo: o estoque de hoje não foi alterado." : ""));
        AvisoSeHouver(PedidoServico.AvisoRegraDePagamento(pedido));
        AvisoSeHouver(await estoque.AvisoEstoqueBaixoAsync(pedido.Materiais));
        return RedirectToAction(nameof(Detalhes), new { id = pedido.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Editar(int id)
    {
        var pedido = await pedidos.CarregarAsync(id);
        if (pedido is null) return NotFound();

        await CarregarClientes();
        return View("Form", pedido);
    }

    [HttpPost]
    public async Task<IActionResult> Editar(int id, [Bind(CamposEditaveis)] Pedido dados, [FromServices] MensagensWhatsApp mensagens)
    {
        var pedido = await pedidos.CarregarAsync(id);
        if (pedido is null) return NotFound();
        var statusAnterior = pedido.Status;

        var cliente = await PrepararEValidar(dados);

        // Só confere a regra se a etapa foi alterada nesta edição (e se não for pedido antigo)
        if (cliente is not null && dados.Status != pedido.Status && !dados.Historico &&
            PedidoServico.ErroStatusSemPagamento(dados, cliente, pedido.ValorPago) is { } erroPagamento)
            ModelState.AddModelError(nameof(Pedido.Status), erroPagamento);

        // Estoque: se o material vai ficar baixado, confere se tem (contando o que a lista antiga devolve)
        var estavaBaixado = pedido.EstoqueBaixado;
        if (PedidoServico.DeveFicarBaixado(dados, estavaBaixado))
            foreach (var falta in await estoque.VerificarFaltasAsync(dados.Materiais, estavaBaixado ? pedido.Materiais : null))
                ModelState.AddModelError(string.Empty, $"Estoque insuficiente — {falta}");

        if (!ModelState.IsValid || cliente is null)
        {
            dados.Id = id;
            dados.EstoqueBaixado = estavaBaixado;
            dados.Pagamentos = pedido.Pagamentos; // para mostrar o "já pago" na tela
            await CarregarClientes();
            return View("Form", dados);
        }

        var msgEstoque = await pedidos.AtualizarAsync(pedido, dados, cliente);

        // Mudou de etapa na edição: abre o WhatsApp sozinho, igual ao botão de avançar
        var msgWhats = pedido.Status != statusAnterior ? AbrirWhatsAppDaEtapa(pedido, mensagens) : "";
        Sucesso("Pedido atualizado." + msgEstoque + msgWhats);
        AvisoSeHouver(await estoque.AvisoEstoqueBaixoAsync(pedido.Materiais));
        if (pedido.ValorPago > pedido.ValorTotal)
            Aviso($"Atenção: o valor já pago ({Real(pedido.ValorPago)}) ficou maior que o novo total ({Real(pedido.ValorTotal)}).");
        else
            AvisoSeHouver(PedidoServico.AvisoRegraDePagamento(pedido));

        return RedirectToAction(nameof(Detalhes), new { id });
    }

    // ==========================================================
    // Andamento
    // ==========================================================

    /// <summary>Passa o pedido para a próxima etapa (Orçamento → Em produção → Pronto → Entregue).</summary>
    [HttpPost]
    public async Task<IActionResult> AvancarStatus(int id, string? returnUrl, [FromServices] MensagensWhatsApp mensagens)
    {
        var pedido = await pedidos.CarregarAsync(id);
        if (pedido is null) return NotFound();

        var resultado = await pedidos.AvancarEtapaAsync(pedido);
        if (!resultado.Avancou)
        {
            if (resultado.Erro is not null) Erro(resultado.Erro);
            return VoltarPara(returnUrl, nameof(Detalhes), new { id });
        }

        Sucesso($"Pedido #{pedido.Id} agora está: {pedido.Status.Nome()}." + (resultado.BaixouEstoque ? " Materiais baixados do estoque." : "") +
                AbrirWhatsAppDaEtapa(pedido, mensagens));
        if (resultado.BaixouEstoque)
            AvisoSeHouver(await estoque.AvisoEstoqueBaixoAsync(pedido.Materiais));

        if (pedido.Status == StatusPedido.Entregue && pedido.ValorRestante > 0)
            Aviso(pedido.CondicaoPagamento == CondicaoPagamento.Depois
                ? $"Pedido #{id} entregue. Ficou para receber depois: {Real(pedido.ValorRestante)}."
                : $"Pedido #{id} entregue com {Real(pedido.ValorRestante)} em aberto. Registre o pagamento quando receber.");

        return VoltarPara(returnUrl, nameof(Detalhes), new { id });
    }

    /// <summary>
    /// Abre sozinho a conversa da cliente no WhatsApp com a mensagem da etapa em que o pedido ACABOU de entrar
    /// (a partir de "Em produção", se a Dani deixou ligado na tela Mensagens). A Dani só confere e aperta Enter.
    /// Como o sistema roda no computador dela, abrir o link aqui abre o WhatsApp na tela dela.
    /// Devolve um complemento para a mensagem verde (ou "" quando não abriu nada).
    /// </summary>
    private static string AbrirWhatsAppDaEtapa(Pedido pedido, MensagensWhatsApp mensagens)
    {
        if (pedido.Historico) return ""; // pedido antigo: não avisa a cliente
        var texto = mensagens.MensagemAutomatica(pedido);
        if (texto is null) return "";

        var link = WhatsApp.Link(pedido.Cliente?.Telefone, texto);
        if (link is null) return " (O WhatsApp não abriu sozinho: a cliente está sem um número válido no cadastro.)";

        DaniGestao.Desktop.Visual.AbrirFora(link);
        return " O WhatsApp da cliente foi aberto com a mensagem pronta: confira e aperte Enter.";
    }

    /// <summary>Muda só a data de entrega (prazo), sem abrir a edição completa. Anota a mudança nas observações.</summary>
    [HttpPost]
    public async Task<IActionResult> AlterarEntrega(int id, DateTime? novaData, string? motivo, string? returnUrl)
    {
        var pedido = await db.Pedidos.FindAsync(id);
        if (pedido is null) return NotFound();

        if (novaData is null)
            Erro("Escolha a nova data de entrega.");
        else if (novaData.Value.Date < pedido.DataPedido.Date)
            Erro($"A nova data não pode ser antes da data do pedido ({pedido.DataPedido:dd/MM/yyyy}).");
        else if (novaData.Value.Date == pedido.DataEntrega.Date)
            Aviso("A data escolhida é a mesma de antes. Nada mudou.");
        else
        {
            var anterior = pedido.DataEntrega;
            pedido.DataEntrega = novaData.Value.Date;

            // Registro da mudança nas observações (ex.: "14/11: prazo alterado de 20/11 para 25/11 — cliente pediu")
            var registro = $"{DateTime.Today:dd/MM}: prazo alterado de {anterior:dd/MM/yyyy} para {pedido.DataEntrega:dd/MM/yyyy}"
                           + (string.IsNullOrWhiteSpace(motivo) ? "" : $" — {motivo.Trim()}");
            var observacoes = string.IsNullOrWhiteSpace(pedido.Observacoes) ? registro : $"{pedido.Observacoes}\n{registro}";
            pedido.Observacoes = observacoes.Length > 500 ? observacoes[^500..] : observacoes;

            await db.SaveChangesAsync();
            Sucesso($"Pedido #{id}: entrega alterada para {pedido.DataEntrega:dddd, dd/MM/yyyy}.");
        }

        return VoltarPara(returnUrl, nameof(Detalhes), new { id });
    }

    /// <summary>Anota quanto tempo a produção levou de verdade (para comparar com o previsto pela ficha).</summary>
    [HttpPost]
    public async Task<IActionResult> RegistrarTempo(int id, int? horas, int? minutos)
    {
        var pedido = await db.Pedidos.Include(p => p.Itens).FirstOrDefaultAsync(p => p.Id == id);
        if (pedido is null) return NotFound();

        if (horas is null && minutos is null)
        {
            pedido.TempoRealMinutos = null;
            await db.SaveChangesAsync();
            Sucesso("Tempo real apagado.");
        }
        else if (horas < 0 || minutos < 0)
            Erro("Informe um tempo válido.");
        else
        {
            pedido.TempoRealMinutos = (horas ?? 0) * 60 + (minutos ?? 0);
            await db.SaveChangesAsync();

            var previsto = pedido.TempoPrevistoMinutos;
            var real = pedido.TempoRealMinutos.Value;
            var comparacao = previsto <= 0 ? "" :
                real > previsto ? $" Levou {(real - previsto).ComoTempo()} a mais que o previsto ({previsto.ComoTempo()})." :
                real < previsto ? $" Levou {(previsto - real).ComoTempo()} a menos que o previsto ({previsto.ComoTempo()})." :
                " Exatamente o previsto!";
            Sucesso($"Tempo real anotado: {real.ComoTempo()}.{comparacao}");
        }

        return RedirectToAction(nameof(Detalhes), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Cancelar(int id)
    {
        var pedido = await db.Pedidos.FindAsync(id);
        if (pedido is null) return NotFound();

        pedido.Status = StatusPedido.Cancelado;
        await db.SaveChangesAsync();
        Sucesso($"Pedido #{pedido.Id} cancelado.");
        if (pedido.EstoqueBaixado)
            Aviso("Os materiais deste pedido já tinham sido baixados e continuam fora do estoque (foram usados na produção). " +
                  "Se algum não foi usado, dê entrada dele na tela de Estoque.");

        return RedirectToAction(nameof(Detalhes), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Excluir(int id)
    {
        var pedido = await pedidos.CarregarAsync(id);
        if (pedido is null) return NotFound();

        // Devolve o material, tira o número do histórico do estoque e libera a numeração (PedidoServico)
        var devolveu = await pedidos.ExcluirAsync(pedido);

        // Apaga do disco a pasta com as fotos do pedido
        var pasta = PastaDoPedido(id);
        if (Directory.Exists(pasta))
            Directory.Delete(pasta, recursive: true);

        Sucesso($"Pedido #{id} excluído." + (devolveu ? " Os materiais voltaram para o estoque." : ""));

        return RedirectToAction(nameof(Index));
    }

    // ==========================================================
    // Orçamento (página para baixar em PDF e mandar no WhatsApp)
    // ==========================================================

    // GET /Pedidos/Orcamento/5
    public async Task<IActionResult> Orcamento(int id, [FromServices] ConfiguracoesServico configuracoes)
    {
        var pedido = await pedidos.CarregarAsync(id);
        if (pedido is null) return NotFound();
        await pedidos.ContarPedidosDaClienteAsync(pedido);

        ViewBag.Atelier = configuracoes.Atual;                           // tela Configurações → Dados do atelier
        ViewBag.ValidadeDias = configuracoes.Atual.ValidadeOrcamentoDias; // tela Configurações
        return View(pedido);
    }

    /// <summary>Nome do PDF do orçamento. Ex.: "Orcamento-0007-Maya.pdf" (usado na tela e ao salvar).</summary>
    public static string NomeArquivoOrcamento(Pedido pedido)
    {
        var nome = $"Orcamento-{pedido.Id:0000}-{WhatsApp.PrimeiroNome(pedido.Cliente?.Nome ?? "cliente")}.pdf";
        return string.Concat(nome.Split(Path.GetInvalidFileNameChars())); // tira caracteres que o Windows não aceita em nome de arquivo
    }

    /// <summary>Pasta onde os PDFs dos orçamentos enviados ficam guardados: Documentos\Dani Gestão\Orçamentos.</summary>
    private static string PastaOrcamentos =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Dani Gestão", "Orçamentos");

    /// <summary>
    /// Botão "Enviar no WhatsApp com PDF" (tela do orçamento).
    /// O navegador gera o PDF e manda para cá. Aqui o sistema:
    ///   1. salva o PDF em Documentos\Dani Gestão\Orçamentos;
    ///   2. copia o ARQUIVO para a área de transferência (como o "Copiar" do Explorador);
    ///   3. abre a conversa da cliente no WhatsApp com a mensagem já escrita.
    /// Aí a Dani só aperta Ctrl+V na conversa e o PDF vai anexado.
    /// (O link do WhatsApp não aceita anexos: o único jeito de anexar sozinho seria a API paga do WhatsApp Business.)
    /// </summary>
    [HttpPost]
    [RequestSizeLimit(30_000_000)]
    public async Task<IActionResult> EnviarOrcamentoWhatsApp(int id, IFormFile? pdf, [FromServices] MensagensWhatsApp mensagens)
    {
        var pedido = await pedidos.CarregarAsync(id);
        if (pedido is null) return NotFound();
        if (pdf is null || pdf.Length == 0) return BadRequest(new { erro = "O PDF não chegou. Tente de novo." });

        var link = WhatsApp.Link(pedido.Cliente?.Telefone, mensagens.OrcamentoPdf(pedido));
        if (link is null) return BadRequest(new { erro = "A cliente está sem um WhatsApp válido no cadastro." });

        // 1. Salva o PDF (substitui se já existir um do mesmo pedido)
        Directory.CreateDirectory(PastaOrcamentos);
        var caminho = Path.Combine(PastaOrcamentos, NomeArquivoOrcamento(pedido));
        await using (var arquivo = System.IO.File.Create(caminho))
            await pdf.CopyToAsync(arquivo);

        // 2. Copia o arquivo para a área de transferência
        var copiado = AreaDeTransferencia.CopiarArquivo(caminho);

        // 3. Abre o WhatsApp fora do sistema (o sistema roda no próprio computador da Dani, então abre lá)
        DaniGestao.Desktop.Visual.AbrirFora(link);

        return Json(new { copiado, caminho, pasta = PastaOrcamentos });
    }

    // ==========================================================
    // Fotos da arte / arquivos do pedido
    // ==========================================================

    private static readonly Dictionary<string, string> TiposPermitidos = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png",
        [".webp"] = "image/webp", [".gif"] = "image/gif", [".pdf"] = "application/pdf"
    };
    private const long TamanhoMaximo = 10 * 1024 * 1024; // 10 MB por arquivo

    /// <summary>Pasta onde ficam as fotos do pedido (fora do wwwroot: só abre com login).</summary>
    private string PastaDoPedido(int pedidoId) => Path.Combine(env.ContentRootPath, "Arquivos", "pedidos", pedidoId.ToString());

    [HttpPost]
    [RequestSizeLimit(110_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 110_000_000)]
    public async Task<IActionResult> EnviarArquivos(int id, List<IFormFile> arquivos, TipoArquivo tipo, string? descricao)
    {
        var pedido = await db.Pedidos.FindAsync(id);
        if (pedido is null) return NotFound();

        // Volta para o cartão certo da tela: Foto final, Pagamento (comprovante) ou Fotos da arte
        var ancora = tipo switch { TipoArquivo.FotoFinal => "foto-final", TipoArquivo.Comprovante => "pagamento", _ => "fotos" };

        if (arquivos is null || arquivos.Count == 0)
        {
            Erro("Escolha pelo menos uma foto ou arquivo para enviar.");
            return RedirectToAction(nameof(Detalhes), null, new { id }, ancora);
        }

        // A foto final é a do pedido entregue
        if (tipo == TipoArquivo.FotoFinal && pedido.Status != StatusPedido.Entregue)
        {
            Erro("A foto final é enviada quando o pedido estiver \"Entregue\".");
            return RedirectToAction(nameof(Detalhes), null, new { id }, ancora);
        }

        var pasta = PastaDoPedido(id);
        Directory.CreateDirectory(pasta);
        var enviados = 0;
        var recusados = new List<string>();

        foreach (var arquivo in arquivos)
        {
            var extensao = Path.GetExtension(arquivo.FileName);
            if (!TiposPermitidos.TryGetValue(extensao, out var contentType))
            {
                recusados.Add($"{arquivo.FileName} (tipo não aceito)");
                continue;
            }
            if (arquivo.Length == 0 || arquivo.Length > TamanhoMaximo)
            {
                recusados.Add($"{arquivo.FileName} (maior que 10 MB)");
                continue;
            }

            var nomeSalvo = $"{Guid.NewGuid():N}{extensao.ToLowerInvariant()}";
            await using (var destino = System.IO.File.Create(Path.Combine(pasta, nomeSalvo)))
                await arquivo.CopyToAsync(destino);

            db.ArquivosPedido.Add(new ArquivoPedido
            {
                PedidoId = id,
                NomeArquivo = nomeSalvo,
                NomeOriginal = Path.GetFileName(arquivo.FileName),
                ContentType = contentType,
                Tamanho = arquivo.Length,
                Tipo = tipo,
                Descricao = string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim(),
                EnviadoEm = DateTime.Now
            });
            enviados++;
        }
        await db.SaveChangesAsync();

        if (enviados > 0) Sucesso(enviados == 1 ? $"{tipo.Nome()} enviado(a)!" : $"{enviados} arquivos enviados ({tipo.Nome()})!");
        if (recusados.Count > 0) Erro("Não enviados: " + string.Join("; ", recusados) + ". Aceita JPG, PNG, WEBP, GIF ou PDF até 10 MB.");

        return RedirectToAction(nameof(Detalhes), null, new { id }, ancora);
    }

    /// <summary>Mostra a foto/arquivo (só para quem está logado).</summary>
    // GET /Pedidos/Arquivo/12
    public async Task<IActionResult> Arquivo(int id)
    {
        var arquivo = await db.ArquivosPedido.FindAsync(id);
        if (arquivo is null) return NotFound();

        var caminho = Path.Combine(PastaDoPedido(arquivo.PedidoId), arquivo.NomeArquivo);
        if (!System.IO.File.Exists(caminho)) return NotFound();

        return PhysicalFile(caminho, arquivo.ContentType, enableRangeProcessing: true);
    }

    [HttpPost]
    public async Task<IActionResult> ExcluirArquivo(int id, int arquivoId)
    {
        var arquivo = await db.ArquivosPedido.FirstOrDefaultAsync(a => a.Id == arquivoId && a.PedidoId == id);
        if (arquivo is null) return NotFound();

        var caminho = Path.Combine(PastaDoPedido(id), arquivo.NomeArquivo);
        if (System.IO.File.Exists(caminho))
            System.IO.File.Delete(caminho);

        db.ArquivosPedido.Remove(arquivo);
        await db.SaveChangesAsync();
        Sucesso("Arquivo excluído.");
        var ancora = arquivo.Tipo switch { TipoArquivo.FotoFinal => "foto-final", TipoArquivo.Comprovante => "pagamento", _ => "fotos" };
        return RedirectToAction(nameof(Detalhes), null, new { id }, ancora);
    }

    [HttpPost]
    public async Task<IActionResult> AlterarTipoArquivo(int id, int arquivoId, TipoArquivo tipo)
    {
        var arquivo = await db.ArquivosPedido.FirstOrDefaultAsync(a => a.Id == arquivoId && a.PedidoId == id);
        if (arquivo is null) return NotFound();

        arquivo.Tipo = tipo;
        await db.SaveChangesAsync();
        Sucesso($"Marcado como \"{tipo.Nome()}\".");
        return RedirectToAction(nameof(Detalhes), new { id });
    }

    // ==========================================================
    // Pagamentos
    // ==========================================================

    [HttpPost]
    public async Task<IActionResult> RegistrarPagamento(int id, decimal valor, FormaPagamento forma, DateTime? data, string? observacao)
    {
        var pedido = await pedidos.CarregarAsync(id);
        if (pedido is null) return NotFound();

        if (!ModelState.IsValid || valor <= 0)
            Erro("Informe um valor de pagamento válido (ex.: 45,00).");
        else if (valor > pedido.ValorRestante)
            Erro($"O valor ({Real(valor)}) é maior que o que falta pagar ({Real(pedido.ValorRestante)}).");
        else
        {
            pedido.Pagamentos.Add(new Pagamento
            {
                Valor = valor,
                Forma = forma,
                Data = data ?? DateTime.Today,
                Observacao = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim()
            });
            await db.SaveChangesAsync();

            Sucesso(pedido.ValorRestante == 0
                ? $"Pagamento de {Real(valor)} registrado. Pedido quitado!"
                : $"Pagamento de {Real(valor)} registrado. Falta {Real(pedido.ValorRestante)}.");
        }

        return RedirectToAction(nameof(Detalhes), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> ExcluirPagamento(int id, int pagamentoId)
    {
        var pagamento = await db.Pagamentos.FirstOrDefaultAsync(p => p.Id == pagamentoId && p.PedidoId == id);
        if (pagamento is null) return NotFound();

        db.Pagamentos.Remove(pagamento);
        await db.SaveChangesAsync();
        Sucesso($"Pagamento de {Real(pagamento.Valor)} removido.");

        return RedirectToAction(nameof(Detalhes), new { id });
    }

    // ==========================================================
    // Auxiliares
    // ==========================================================

    /// <summary>
    /// Parte da TELA da validação: tira as linhas em branco do formulário (itens e materiais) e transforma os erros
    /// das linhas em mensagens no topo ("Item 2: Informe o produto."). Depois chama o PedidoServico, que aplica
    /// as regras do atelier, e coloca os erros dele no ModelState. Devolve a cliente (ou null).
    /// </summary>
    private async Task<Cliente?> PrepararEValidar(Pedido pedido)
    {
        // 1) Linhas de item em branco (sem produto, sem preço e sem adicionais) são ignoradas
        var vazias = pedido.Itens
            .Select((item, indice) => (item, indice))
            .Where(x => string.IsNullOrWhiteSpace(x.item.Produto) && x.item.PrecoBase == 0 && x.item.Adicionais.Count == 0)
            .Select(x => x.indice)
            .ToHashSet();

        foreach (var chave in ModelState.Keys.Where(k => k.StartsWith("Itens[")).ToList())
        {
            var fim = chave.IndexOf(']');
            if (fim > 6 && int.TryParse(chave[6..fim], out var indice) && vazias.Contains(indice))
                ModelState.Remove(chave);
        }
        pedido.Itens = pedido.Itens.Where((_, indice) => !vazias.Contains(indice)).ToList();

        // 2) Erros dos itens viram mensagens no topo ("Item 2: Informe o produto.")
        foreach (var (chave, entrada) in ModelState.Where(e => e.Key.StartsWith("Itens[") && e.Value!.Errors.Count > 0).ToList())
        {
            var fim = chave.IndexOf(']');
            var numero = int.TryParse(chave[6..fim], out var i) ? i + 1 : 0;
            foreach (var erro in entrada!.Errors)
                ModelState.AddModelError(string.Empty, $"Item {numero}: {erro.ErrorMessage}");
        }

        // 3) Linhas de material extra sem material escolhido são ignoradas; os erros das outras vão para o topo
        foreach (var chave in ModelState.Keys.Where(k => k.StartsWith("Materiais[")).ToList())
        {
            var fim = chave.IndexOf(']');
            if (fim > 10 && int.TryParse(chave[10..fim], out var indice)
                && indice < pedido.Materiais.Count && pedido.Materiais[indice].MaterialId == 0)
                ModelState.Remove(chave);
        }
        foreach (var (chave, entrada) in ModelState.Where(e => e.Key.StartsWith("Materiais[") && e.Value!.Errors.Count > 0).ToList())
        {
            var fim = chave.IndexOf(']');
            var numero = int.TryParse(chave[10..fim], out var i) ? i + 1 : 0;
            foreach (var erro in entrada!.Errors)
                ModelState.AddModelError(string.Empty, $"Material {numero}: {erro.ErrorMessage}");
        }

        // 4) Regras do atelier (PedidoServico): preço, ficha, materiais, cliente, datas, entrega e pagamento
        var (cliente, erros) = await pedidos.PrepararAsync(pedido);
        foreach (var erro in erros)
            ModelState.AddModelError(erro.Campo, erro.Mensagem);
        return cliente;
    }

    /// <summary>Mostra a mensagem amarela, se houver alguma.</summary>
    private void AvisoSeHouver(string? mensagem)
    {
        if (mensagem is not null) Aviso(mensagem);
    }

    private async Task CarregarClientes()
    {
        var clientes = await db.Clientes.OrderBy(c => c.Nome).ToListAsync();
        ViewBag.Clientes = new SelectList(clientes, nameof(Cliente.Id), nameof(Cliente.Nome));
        ViewBag.TemClientes = clientes.Count > 0;

        // Usado pelo JavaScript do formulário: endereço e se é fiel (pode pagar depois)
        ViewBag.ClientesInfo = clientes.ToDictionary(
            c => c.Id.ToString(),
            c => new { endereco = c.EnderecoCompleto, recorrente = c.Recorrente });

        // Materiais do estoque para a lista "Materiais utilizados"
        var materiais = await db.Materiais.OrderBy(m => m.Nome).ToListAsync();
        ViewBag.MateriaisEstoque = materiais;
        ViewBag.MateriaisInfo = materiais.ToDictionary(
            m => m.Id.ToString(),
            m => new { nome = m.Nome, sigla = m.Sigla, estoque = m.QuantidadeAtual, controla = m.ControlaEstoque });

        // Catálogo: produtos (só os ativos aparecem na lista) e a ficha de todos (tempo + materiais por peça)
        var produtos = await db.Produtos.Include(p => p.Materiais).OrderBy(p => p.Nome).AsSplitQuery().ToListAsync();
        ViewBag.ProdutosCatalogo = produtos.Where(p => p.Ativo).ToList();
        ViewBag.FichasCatalogo = produtos.ToDictionary(
            p => p.Id.ToString(),
            p => new
            {
                tempo = p.TempoProducaoMinutos,
                pecas = Math.Max(1, p.PecasPorLote),
                materiais = p.Materiais.Select(pm => new { id = pm.MaterialId, qtd = pm.Quantidade })
            });
        ViewBag.AdicionaisCatalogo = await db.Adicionais.Where(a => a.Ativo).OrderBy(a => a.Nome).ToListAsync();
        var precificacao = await PrecificacaoDados.ConfiguracaoAsync(db);
        ViewBag.PercentualCartao = precificacao.PercentualCartao;
        ViewBag.ValorTaxaUrgencia = precificacao.ValorTaxaUrgencia;
    }
}
