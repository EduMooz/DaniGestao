using System.Globalization;
using DaniGestao.Data;
using DaniGestao.Models;
using DaniGestao.Servicos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Controllers;

/// <summary>Pedidos: itens, entrega/retirada, andamento e pagamentos.</summary>
public class PedidosController(PapelariaContext db, IConfiguration config, IWebHostEnvironment env) : BaseController
{
    private const string CamposEditaveis =
        "ClienteId,DataPedido,DataEntrega,FormaEntrega,EnderecoEntrega,ValorFrete,TaxaUrgencia,CondicaoPagamento,Status,Observacoes,Itens,Materiais";

    private static readonly CultureInfo PtBR = CultureInfo.GetCultureInfo("pt-BR");
    private static string Real(decimal valor) => valor.ToString("C", PtBR);

    // ==========================================================
    // Lista
    // ==========================================================

    // GET /Pedidos?filtro=abertos&busca=planner
    // filtro: "abertos" (padrão), "atrasados", "areceber", "todos" ou o nome de um status (ex.: "Pronto")
    public async Task<IActionResult> Index(string? filtro, string? busca)
    {
        filtro = string.IsNullOrWhiteSpace(filtro) ? "abertos" : filtro;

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

        ViewBag.Filtro = filtro;
        ViewBag.Busca = busca;
        return View(pedidos);
    }

    public async Task<IActionResult> Detalhes(int id)
    {
        var pedido = await CarregarPedido(id);
        return pedido is null ? NotFound() : View(pedido);
    }

    // ==========================================================
    // Novo / Editar
    // ==========================================================

    [HttpGet]
    public async Task<IActionResult> Novo(int? clienteId)
    {
        await CarregarClientes();
        var pedido = new Pedido { ClienteId = clienteId ?? 0 };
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

        // Cliente não recorrente só pode começar em "Em produção" (ou depois) com o pagamento recebido
        if (cliente is not null)
            ValidarStatusComPagamento(pedido, cliente, pagamentoValor ?? 0);

        // Se já vai começar "Em produção" (ou depois), precisa ter material no estoque
        if (pedido.UsaMateriais)
            foreach (var falta in await VerificarFaltas(pedido.Materiais))
                ModelState.AddModelError(string.Empty, $"Estoque insuficiente — {falta}");

        if (!ModelState.IsValid || cliente is null)
        {
            ViewBag.PagamentoValor = pagamentoValor;
            ViewBag.PagamentoForma = pagamentoForma;
            await CarregarClientes();
            return View("Form", pedido);
        }

        if (pagamentoValor > 0)
            pedido.Pagamentos.Add(new Pagamento { Data = pedido.DataPedido, Valor = pagamentoValor.Value, Forma = pagamentoForma, Observacao = "Recebido ao fazer o pedido" });

        db.Pedidos.Add(pedido);
        await db.SaveChangesAsync(); // salva primeiro para ter o número do pedido no histórico do estoque

        if (pedido.UsaMateriais && pedido.Materiais.Count > 0)
        {
            await MovimentarEstoque(pedido.Materiais, -1, pedido.Id);
            pedido.EstoqueBaixado = true;
            await db.SaveChangesAsync();
        }

        Sucesso($"Pedido #{pedido.Id} registrado!" + (pedido.EstoqueBaixado ? " Materiais baixados do estoque." : ""));
        AvisarRegraDePagamento(pedido);
        await AvisarEstoqueBaixo(pedido.Materiais);
        return RedirectToAction(nameof(Detalhes), new { id = pedido.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Editar(int id)
    {
        var pedido = await CarregarPedido(id);
        if (pedido is null) return NotFound();

        await CarregarClientes();
        return View("Form", pedido);
    }

    [HttpPost]
    public async Task<IActionResult> Editar(int id, [Bind(CamposEditaveis)] Pedido dados)
    {
        var pedido = await CarregarPedido(id);
        if (pedido is null) return NotFound();

        var cliente = await PrepararEValidar(dados);

        // Só confere a regra se a etapa foi alterada nesta edição
        if (cliente is not null && dados.Status != pedido.Status)
            ValidarStatusComPagamento(dados, cliente, pedido.ValorPago);

        // Estoque: os materiais ficam baixados em "Em produção", "Pronto" e "Entregue"
        // (e continuam baixados se um pedido que já tinha sido produzido for cancelado)
        var estavaBaixado = pedido.EstoqueBaixado;
        var materiaisAntigos = pedido.Materiais.Select(m => new PedidoMaterial { MaterialId = m.MaterialId, Quantidade = m.Quantidade }).ToList();
        var deveFicarBaixado = dados.UsaMateriais || (dados.Status == StatusPedido.Cancelado && estavaBaixado);

        if (deveFicarBaixado)
            foreach (var falta in await VerificarFaltas(dados.Materiais, estavaBaixado ? materiaisAntigos : null))
                ModelState.AddModelError(string.Empty, $"Estoque insuficiente — {falta}");

        if (!ModelState.IsValid || cliente is null)
        {
            dados.Id = id;
            dados.EstoqueBaixado = estavaBaixado;
            dados.Pagamentos = pedido.Pagamentos; // para mostrar o "já pago" na tela
            await CarregarClientes();
            return View("Form", dados);
        }

        pedido.ClienteId = dados.ClienteId;
        pedido.Cliente = cliente;
        pedido.DataPedido = dados.DataPedido;
        pedido.DataEntrega = dados.DataEntrega;
        pedido.FormaEntrega = dados.FormaEntrega;
        pedido.EnderecoEntrega = dados.EnderecoEntrega;
        pedido.ValorFrete = dados.ValorFrete;
        pedido.TaxaUrgencia = dados.TaxaUrgencia;
        pedido.CondicaoPagamento = dados.CondicaoPagamento;
        pedido.Status = dados.Status;
        pedido.Observacoes = dados.Observacoes;

        // Troca a lista de itens pela que veio do formulário
        db.ItensPedido.RemoveRange(pedido.Itens);
        pedido.Itens = dados.Itens;

        // Estoque: devolve o que tinha sido baixado e baixa de novo pela lista nova (se for o caso)
        if (estavaBaixado)
            await MovimentarEstoque(materiaisAntigos, +1, pedido.Id);
        db.PedidoMateriais.RemoveRange(pedido.Materiais);
        pedido.Materiais = dados.Materiais;
        if (deveFicarBaixado)
            await MovimentarEstoque(pedido.Materiais, -1, pedido.Id);
        pedido.EstoqueBaixado = deveFicarBaixado && pedido.Materiais.Count > 0;

        await db.SaveChangesAsync();

        var msgEstoque =
            !estavaBaixado && pedido.EstoqueBaixado ? " Materiais baixados do estoque." :
            estavaBaixado && !pedido.EstoqueBaixado ? " Materiais devolvidos ao estoque." :
            estavaBaixado ? " Estoque ajustado à nova lista de materiais." : "";
        Sucesso("Pedido atualizado." + msgEstoque);
        await AvisarEstoqueBaixo(pedido.Materiais);
        if (pedido.ValorPago > pedido.ValorTotal)
            Aviso($"Atenção: o valor já pago ({Real(pedido.ValorPago)}) ficou maior que o novo total ({Real(pedido.ValorTotal)}).");
        else
            AvisarRegraDePagamento(pedido);

        return RedirectToAction(nameof(Detalhes), new { id });
    }

    // ==========================================================
    // Andamento
    // ==========================================================

    /// <summary>Passa o pedido para a próxima etapa (Orçamento → Em produção → Pronto → Entregue).</summary>
    [HttpPost]
    public async Task<IActionResult> AvancarStatus(int id, string? returnUrl)
    {
        var pedido = await CarregarPedido(id);
        if (pedido is null) return NotFound();

        var proximo = pedido.Status.Proximo();
        if (proximo is null) return VoltarPara(returnUrl, nameof(Detalhes), new { id });

        // Regra do atelier: só sai do Orçamento (arte e produção) com o pagamento (ou a entrada) recebido
        if (pedido.Status == StatusPedido.Orcamento && !pedido.PodeIniciarProducao)
        {
            Erro(pedido.CondicaoPagamento == CondicaoPagamento.Metade
                ? $"Pedido #{id}: falta receber a entrada de 50% ({Real(pedido.FaltaParaProduzir)}) para começar a arte."
                : $"Pedido #{id}: o pagamento é antecipado. Falta receber {Real(pedido.FaltaParaProduzir)} para começar a arte.");
            return VoltarPara(returnUrl, nameof(Detalhes), new { id });
        }

        // Ao entrar "Em produção": confere e dá baixa nos materiais do estoque
        var baixouAgora = false;
        if (proximo == StatusPedido.EmProducao && !pedido.EstoqueBaixado && pedido.Materiais.Count > 0)
        {
            var faltas = await VerificarFaltas(pedido.Materiais);
            if (faltas.Count > 0)
            {
                Erro($"Pedido #{id}: não dá para começar a produção, falta material no estoque — {string.Join("; ", faltas)}. " +
                     "Dê entrada no Estoque ou ajuste a lista de materiais do pedido.");
                return VoltarPara(returnUrl, nameof(Detalhes), new { id });
            }
            await MovimentarEstoque(pedido.Materiais, -1, pedido.Id);
            pedido.EstoqueBaixado = true;
            baixouAgora = true;
        }

        pedido.Status = proximo.Value;
        await db.SaveChangesAsync();
        Sucesso($"Pedido #{pedido.Id} agora está: {pedido.Status.Nome()}." + (baixouAgora ? " Materiais baixados do estoque." : ""));
        if (baixouAgora)
            await AvisarEstoqueBaixo(pedido.Materiais);

        if (pedido.Status == StatusPedido.Entregue && pedido.ValorRestante > 0)
            Aviso(pedido.CondicaoPagamento == CondicaoPagamento.Depois
                ? $"Pedido #{id} entregue. Ficou para receber depois: {Real(pedido.ValorRestante)}."
                : $"Pedido #{id} entregue com {Real(pedido.ValorRestante)} em aberto. Registre o pagamento quando receber.");

        return VoltarPara(returnUrl, nameof(Detalhes), new { id });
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
        var pedido = await CarregarPedido(id);
        if (pedido is null) return NotFound();

        // Pedido excluído (ex.: cadastrado por engano): devolve ao estoque o que tinha sido baixado
        var devolveu = pedido.EstoqueBaixado && pedido.Materiais.Count > 0;
        if (devolveu)
            await MovimentarEstoque(pedido.Materiais, +1, pedido.Id);

        db.Pedidos.Remove(pedido); // itens, pagamentos, materiais e fotos são excluídos junto (cascata)
        await db.SaveChangesAsync();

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
    public async Task<IActionResult> Orcamento(int id)
    {
        var pedido = await CarregarPedido(id);
        if (pedido is null) return NotFound();

        ViewBag.Atelier = config.GetSection("Atelier");
        ViewBag.ValidadeDias = config.GetValue("Atelier:ValidadeOrcamentoDias", 7);
        return View(pedido);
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

        if (arquivos is null || arquivos.Count == 0)
        {
            Erro("Escolha pelo menos uma foto ou arquivo para enviar.");
            return RedirectToAction(nameof(Detalhes), new { id });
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

        if (enviados > 0) Sucesso(enviados == 1 ? "Arquivo enviado!" : $"{enviados} arquivos enviados!");
        if (recusados.Count > 0) Erro("Não enviados: " + string.Join("; ", recusados) + ". Aceita JPG, PNG, WEBP, GIF ou PDF até 10 MB.");

        return RedirectToAction(nameof(Detalhes), new { id });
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
        return RedirectToAction(nameof(Detalhes), new { id });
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
        var pedido = await CarregarPedido(id);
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

    private Task<Pedido?> CarregarPedido(int id) =>
        db.Pedidos
            .Include(p => p.Cliente)
            .Include(p => p.Itens).ThenInclude(i => i.Adicionais)
            .Include(p => p.Pagamentos.OrderBy(pg => pg.Data))
            .Include(p => p.Materiais).ThenInclude(pm => pm.Material)
            .Include(p => p.Arquivos.OrderByDescending(a => a.EnviadoEm))
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == id);

    /// <summary>
    /// Limpa as linhas de item vazias, aplica as regras do atelier e devolve o cliente
    /// (ou null se não encontrado). Os erros ficam no ModelState.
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

        if (pedido.Itens.Count == 0)
            ModelState.AddModelError(string.Empty, "Adicione pelo menos um item ao pedido.");

        // Preço de cada unidade = preço base + adicionais (ex.: 90 + nome em dourado 10 = 100)
        foreach (var item in pedido.Itens)
        {
            item.Adicionais = item.Adicionais.Where(a => !string.IsNullOrWhiteSpace(a.Descricao)).ToList();
            item.PrecoUnitario = item.PrecoBase + item.Adicionais.Sum(a => a.Valor);
        }

        // 2) Erros dos itens viram mensagens no topo ("Item 2: Informe o produto.")
        foreach (var (chave, entrada) in ModelState.Where(e => e.Key.StartsWith("Itens[") && e.Value!.Errors.Count > 0).ToList())
        {
            var fim = chave.IndexOf(']');
            var numero = int.TryParse(chave[6..fim], out var i) ? i + 1 : 0;
            foreach (var erro in entrada!.Errors)
                ModelState.AddModelError(string.Empty, $"Item {numero}: {erro.ErrorMessage}");
        }

        // 3) Produtos do catálogo: confere o vínculo e copia o tempo de produção da ficha
        var idsProdutos = pedido.Itens.Where(i => i.ProdutoId > 0).Select(i => i.ProdutoId!.Value).Distinct().ToList();
        var produtos = await db.Produtos.Include(p => p.Materiais)
            .Where(p => idsProdutos.Contains(p.Id))
            .AsSplitQuery()
            .ToDictionaryAsync(p => p.Id);
        foreach (var item in pedido.Itens)
        {
            if (item.ProdutoId is int idProduto && produtos.TryGetValue(idProduto, out var produto))
                item.TempoPrevistoMinutos = produto.TempoProducaoMinutos;
            else
            {
                item.ProdutoId = null;
                item.TempoPrevistoMinutos = 0;
            }
        }

        // 4) Materiais extras (escolhidos à mão): ignora linhas sem material, junta material repetido e confere se existe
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
        var extras = pedido.Materiais
            .Where(m => m.MaterialId > 0)
            .GroupBy(m => m.MaterialId)
            .Select(g => new PedidoMaterial { MaterialId = g.Key, Quantidade = Math.Round(g.Sum(m => m.Quantidade), 3), Extra = true })
            .ToList();
        var idsMateriais = extras.Select(m => m.MaterialId).ToList();
        var existentes = await db.Materiais.Where(m => idsMateriais.Contains(m.Id)).Select(m => m.Id).ToListAsync();
        if (existentes.Count != idsMateriais.Count)
            ModelState.AddModelError(string.Empty, "Algum material escolhido não existe mais no estoque.");

        // 5) Materiais da ficha: quantidade da ficha × quantidade do item (recalculado a cada vez que o pedido é salvo)
        var daFicha = pedido.Itens
            .Where(i => i.ProdutoId is not null)
            .SelectMany(i => produtos[i.ProdutoId!.Value].Materiais.Select(pm => (pm.MaterialId, Quantidade: pm.Quantidade * i.Quantidade)))
            .GroupBy(x => x.MaterialId)
            .Select(g => new PedidoMaterial { MaterialId = g.Key, Quantidade = Math.Round(g.Sum(x => x.Quantidade), 3), Extra = false })
            .Where(m => m.Quantidade > 0)
            .ToList();
        pedido.Materiais = daFicha.Concat(extras).ToList();

        // 6) Cliente
        Cliente? cliente = null;
        if (pedido.ClienteId > 0)
        {
            cliente = await db.Clientes.FindAsync(pedido.ClienteId);
            if (cliente is null)
                ModelState.AddModelError(nameof(Pedido.ClienteId), "Cliente não encontrado.");
        }

        // 7) Datas
        if (pedido.DataEntrega.Date < pedido.DataPedido.Date)
            ModelState.AddModelError(nameof(Pedido.DataEntrega), "O prazo de entrega não pode ser antes da data do pedido.");

        // 8) Entrega ou retirada
        if (pedido.FormaEntrega == FormaEntrega.Retirada)
        {
            pedido.EnderecoEntrega = null;
            pedido.ValorFrete = 0; // retirada não tem frete
        }
        else if (string.IsNullOrWhiteSpace(pedido.EnderecoEntrega))
        {
            if (!string.IsNullOrWhiteSpace(cliente?.EnderecoCompleto))
                pedido.EnderecoEntrega = cliente.EnderecoCompleto; // usa o endereço do cadastro
            else if (cliente is not null)
                ModelState.AddModelError(nameof(Pedido.EnderecoEntrega), "Informe o endereço de entrega (o cliente não tem endereço no cadastro).");
        }

        // 9) Pagar depois só para cliente recorrente
        if (pedido.CondicaoPagamento == CondicaoPagamento.Depois && cliente is { Recorrente: false })
            ModelState.AddModelError(nameof(Pedido.CondicaoPagamento),
                "\"Pagar depois\" é só para clientes recorrentes. Marque o cliente como recorrente no cadastro ou escolha outra condição.");

        return cliente;
    }

    /// <summary>
    /// Regra do atelier no cadastro/edição: cliente que NÃO é recorrente só pode ter o pedido salvo
    /// como "Elaboração de arte", "Em produção", "Pronto" ou "Entregue" se o pagamento exigido pela condição já foi recebido.
    /// </summary>
    private void ValidarStatusComPagamento(Pedido pedido, Cliente cliente, decimal valorPago)
    {
        if (cliente.Recorrente || pedido.Status is StatusPedido.Orcamento or StatusPedido.Cancelado)
            return;

        var falta = pedido.EntradaNecessaria - valorPago;
        if (falta > 0)
            ModelState.AddModelError(nameof(Pedido.Status),
                $"Cliente não recorrente: para salvar como \"{pedido.Status.Nome()}\" é preciso ter recebido " +
                $"{Real(pedido.EntradaNecessaria)} ({pedido.CondicaoPagamento.Nome()}). Falta {Real(falta)}. " +
                "Salve como Orçamento ou informe o valor recebido.");
    }

    /// <summary>Avisa (sem bloquear) quando o pedido foi colocado em produção sem o pagamento exigido.</summary>
    private void AvisarRegraDePagamento(Pedido pedido)
    {
        if (pedido.Status != StatusPedido.Orcamento && pedido.Status != StatusPedido.Cancelado && !pedido.PodeIniciarProducao)
            Aviso($"Atenção: este pedido está \"{pedido.Status.Nome()}\" mas ainda falta {Real(pedido.FaltaParaProduzir)} " +
                  $"da condição \"{pedido.CondicaoPagamento.Nome()}\".");
    }

    // ---------- Estoque ----------

    /// <summary>Lista o que falta no estoque para a lista de materiais (considerando o que será devolvido antes).</summary>
    private async Task<List<string>> VerificarFaltas(IEnumerable<PedidoMaterial> necessarios, IEnumerable<PedidoMaterial>? devolvidos = null)
    {
        // Soma o mesmo material (da ficha + extra) antes de comparar com o estoque
        var lista = necessarios.GroupBy(m => m.MaterialId).Select(g => (MaterialId: g.Key, Quantidade: g.Sum(m => m.Quantidade))).ToList();
        var ids = lista.Select(m => m.MaterialId).ToList();
        var materiais = await db.Materiais.Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id);
        var devolucao = (devolvidos ?? Enumerable.Empty<PedidoMaterial>()).GroupBy(d => d.MaterialId).ToDictionary(g => g.Key, g => g.Sum(d => d.Quantidade));

        var faltas = new List<string>();
        foreach (var (materialId, quantidade) in lista)
        {
            if (!materiais.TryGetValue(materialId, out var m) || !m.ControlaEstoque) continue; // item só de custo: não tem estoque
            var disponivel = m.QuantidadeAtual + devolucao.GetValueOrDefault(materialId);
            if (quantidade > disponivel + 0.0001)
                faltas.Add($"{m.Nome}: precisa {m.TipoMedida.Formatar(quantidade)}, tem {m.TipoMedida.Formatar(disponivel)}");
        }
        return faltas;
    }

    /// <summary>Tira (sinal -1) ou devolve (sinal +1) os materiais no estoque. Salva junto com o pedido.</summary>
    private async Task MovimentarEstoque(IEnumerable<PedidoMaterial> lista, int sinal, int pedidoId)
    {
        var itens = lista.ToList();
        var ids = itens.Select(m => m.MaterialId).Distinct().ToList();
        var materiais = await db.Materiais.Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id);

        foreach (var pm in itens)
        {
            if (!materiais.TryGetValue(pm.MaterialId, out var m) || !m.ControlaEstoque) continue; // item só de custo
            var antes = m.QuantidadeAtual;
            m.QuantidadeAtual = Math.Max(0, Math.Round(m.QuantidadeAtual + sinal * pm.Quantidade, 3));
            m.AtualizadoEm = DateTime.Now;
            HistoricoEstoque.Registrar(db, m,
                sinal < 0 ? TipoMovimentacao.BaixaPedido : TipoMovimentacao.DevolucaoPedido,
                m.QuantidadeAtual - antes, pedidoId, $"Pedido #{pedidoId}");
        }
    }

    /// <summary>Depois da baixa, avisa se algum material chegou no mínimo ou esgotou.</summary>
    private async Task AvisarEstoqueBaixo(IEnumerable<PedidoMaterial> lista)
    {
        var ids = lista.Select(m => m.MaterialId).Distinct().ToList();
        if (ids.Count == 0) return;
        var baixos = await db.Materiais
            .Where(m => ids.Contains(m.Id) && m.ControlaEstoque && m.QuantidadeAtual <= m.QuantidadeMinima)
            .OrderBy(m => m.Nome)
            .ToListAsync();
        if (baixos.Count > 0)
            Aviso("Estoque baixo: " + string.Join(", ", baixos.Select(m => $"{m.Nome} ({m.QuantidadeTexto})")) + ". Hora de comprar.");
    }

    private async Task CarregarClientes()
    {
        var clientes = await db.Clientes.OrderBy(c => c.Nome).ToListAsync();
        ViewBag.Clientes = new SelectList(clientes, nameof(Cliente.Id), nameof(Cliente.Nome));
        ViewBag.TemClientes = clientes.Count > 0;

        // Usado pelo JavaScript do formulário: endereço e se é recorrente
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
            p => new { tempo = p.TempoProducaoMinutos, materiais = p.Materiais.Select(pm => new { id = pm.MaterialId, qtd = pm.Quantidade }) });
        ViewBag.AdicionaisCatalogo = await db.Adicionais.Where(a => a.Ativo).OrderBy(a => a.Nome).ToListAsync();
        var precificacao = await PrecificacaoDados.ConfiguracaoAsync(db);
        ViewBag.PercentualCartao = precificacao.PercentualCartao;
        ViewBag.ValorTaxaUrgencia = precificacao.ValorTaxaUrgencia;
    }
}
