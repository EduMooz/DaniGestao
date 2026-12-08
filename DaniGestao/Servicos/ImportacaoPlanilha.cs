using System.Text.RegularExpressions;
using DaniGestao.Data;
using DaniGestao.Models;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Servicos;

/// <summary>
/// Importa e SINCRONIZA clientes e pedidos da planilha de controle da Dani (abas "Clientes" e "Pedidos").
/// As abas e colunas são achadas pelo título do cabeçalho, então a ordem das colunas pode mudar.
///
/// Regras:
///  • Cliente nova → cadastra. Cliente que já existe (mesmo nome) → ATUALIZA com o que mudou na planilha
///    (telefone, bairro, cidade, aniversário, filhos, como conheceu, observação), sem apagar o que só existe no sistema.
///  • Pedido novo → entra como "Pedido antigo" (Historico = true): não mexe no estoque.
///    Pedido que veio da planilha antes (reconhecido pelo nº) → ATUALIZA data, entrega, cliente, produto, valor e custo.
///  • Pedidos feitos direto no sistema nunca são alterados pela planilha.
///  • Com simular = true faz tudo, mas não grava nada (é a prévia mostrada antes de confirmar).
/// </summary>
public class ImportacaoPlanilha(PapelariaContext db)
{
    private const string MarcaImportacao = "Importado da planilha";
    private static readonly Regex NumeroImportado = new(@"Importado da planilha \(pedido nº (\d+)\)", RegexOptions.Compiled);

    public async Task<ResultadoImportacao> ImportarAsync(Stream arquivo, bool simular)
    {
        var r = new ResultadoImportacao { Simulacao = simular };

        // ---------- 1. Achar as abas pelo cabeçalho ----------
        AbaExcel? abaClientes = null, abaPedidos = null;
        int cabClientes = 0, cabPedidos = 0;
        foreach (var aba in LeitorExcel.Ler(arquivo))
        {
            var c1 = aba.AcharCabecalho("nome da cliente", "telefone", "bairro");
            if (abaClientes is null && c1 > 0) { abaClientes = aba; cabClientes = c1; continue; }

            var c2 = aba.AcharCabecalho("data do pedido", "nome da cliente", "produto", "valor");
            if (abaPedidos is null && c2 > 0) { abaPedidos = aba; cabPedidos = c2; }
        }
        if (abaClientes is null && abaPedidos is null)
            throw new InvalidDataException("Não encontrei as abas de clientes e pedidos. Confira se é a planilha de controle (com as colunas \"Nome da cliente\", \"Telefone\", \"Data do pedido\"...).");
        r.AbaClientes = abaClientes?.Nome;
        r.AbaPedidos = abaPedidos?.Nome;

        // ---------- 2. O que já existe no sistema ----------
        var clientesPorNome = (await db.Clientes.ToListAsync())
            .GroupBy(c => LeitorExcel.Normalizar(c.Nome))
            .ToDictionary(g => g.Key, g => g.First());

        var pedidosExistentes = await db.Pedidos
            .Include(p => p.Cliente).Include(p => p.Itens).Include(p => p.Pagamentos)
            .AsSplitQuery().ToListAsync();

        // Pedidos que vieram da planilha: reconhecidos pelo nº anotado nas observações ("Importado da planilha (pedido nº 12)")
        var pedidosDaPlanilha = pedidosExistentes
            .Select(p => (Pedido: p, Numero: NumeroDaPlanilha(p)))
            .Where(x => x.Numero is not null)
            .GroupBy(x => x.Numero!.Value)
            .ToDictionary(g => g.Key, g => g.First().Pedido);

        // Para planilhas antigas sem nº: reconhece pelo trio cliente + data + valor
        var chavesPedidos = pedidosExistentes
            .Select(p => ChavePedido(p.Cliente?.Nome, p.DataPedido, p.ValorTotal))
            .ToHashSet();
        var idsUsados = pedidosExistentes.Select(p => p.Id).ToHashSet();

        var produtosPorNome = (await db.Produtos.ToListAsync())
            .GroupBy(p => LeitorExcel.Normalizar(p.Nome))
            .ToDictionary(g => g.Key, g => g.First().Id);

        // Data da primeira compra de cada cliente (vira a data de cadastro dela no sistema)
        var primeiraCompra = new Dictionary<string, DateTime>();
        if (abaPedidos is not null)
        {
            int colCli = abaPedidos.Coluna(cabPedidos, "nome da cliente"), colData = abaPedidos.Coluna(cabPedidos, "data do pedido");
            for (var linha = cabPedidos + 1; linha <= abaPedidos.UltimaLinha; linha++)
            {
                var nome = LeitorExcel.Normalizar(abaPedidos.Texto(linha, colCli));
                if (nome == "" || abaPedidos.Data(linha, colData) is not { } data) continue;
                if (!primeiraCompra.TryGetValue(nome, out var atual) || data < atual) primeiraCompra[nome] = data;
            }
        }

        // ---------- 3. Clientes ----------
        if (abaClientes is not null)
        {
            var a = abaClientes;
            int colNome = a.Coluna(cabClientes, "nome da cliente"), colTel = a.Coluna(cabClientes, "telefone"),
                colBairro = a.Coluna(cabClientes, "bairro"), colCidade = a.Coluna(cabClientes, "cidade"),
                colAniv = a.Coluna(cabClientes, "aniversario"), colFilhos = a.Coluna(cabClientes, "filhos"),
                colOrigem = a.Coluna(cabClientes, "como conheceu"), colObs = a.Coluna(cabClientes, "observacoes");

            for (var linha = cabClientes + 1; linha <= a.UltimaLinha; linha++)
            {
                var nome = a.Texto(linha, colNome);
                if (nome is null) continue;
                var chave = LeitorExcel.Normalizar(nome);
                var dados = new DadosCliente(
                    Telefone: FormatarTelefone(a.Texto(linha, colTel)),
                    Bairro: a.Texto(linha, colBairro),
                    Cidade: Cortar(a.Texto(linha, colCidade), 60),
                    Aniversario: a.Data(linha, colAniv),
                    Filhos: a.Texto(linha, colFilhos),
                    ComoConheceu: a.Texto(linha, colOrigem),
                    Observacao: a.Texto(linha, colObs));

                // Já cadastrada: atualiza o que mudou
                if (clientesPorNome.TryGetValue(chave, out var existente))
                {
                    var mudancas = AtualizarCliente(existente, dados);
                    if (mudancas.Count > 0) r.ClientesAtualizados++; else r.ClientesExistentes++;
                    r.Clientes.Add(new LinhaClienteImportado(linha, nome, existente.Telefone, existente.Cidade, JaExiste: true, mudancas));
                    continue;
                }

                var cliente = new Cliente
                {
                    Nome = Cortar(nome, 100)!,
                    Telefone = dados.Telefone,
                    Endereco = dados.Retira ? null : Cortar(dados.Bairro, 200),
                    Cidade = dados.Cidade,
                    Aniversario = dados.Aniversario,
                    Observacoes = Cortar(Juntar("\n",
                        dados.Observacao,
                        Rotulo("Filhos", dados.Filhos),
                        Rotulo("Como conheceu", dados.ComoConheceu),
                        dados.RetiraNoAtelier ? "Costuma retirar no atelier." : null), 500),
                    CadastradoEm = primeiraCompra.TryGetValue(chave, out var desde) ? desde : DateTime.Now
                };
                if (dados.Telefone == "") r.Avisos.Add($"Clientes, linha {linha}: {nome} está sem telefone. Complete depois no cadastro.");

                db.Clientes.Add(cliente);
                clientesPorNome[chave] = cliente;
                r.ClientesNovos++;
                r.Clientes.Add(new LinhaClienteImportado(linha, nome, dados.Telefone, cliente.Cidade, JaExiste: false));
            }
        }

        // ---------- 4. Pedidos ----------
        var novosPedidos = new List<Pedido>();
        if (abaPedidos is not null)
        {
            var a = abaPedidos;
            int colNum = a.Coluna(cabPedidos, "no do pedido"), colData = a.Coluna(cabPedidos, "data do pedido"),
                colCli = a.Coluna(cabPedidos, "nome da cliente"), colTel = a.Coluna(cabPedidos, "telefone"),
                colProd = a.Coluna(cabPedidos, "produto"), colCat = a.Coluna(cabPedidos, "categoria"),
                colValor = a.Coluna(cabPedidos, "valor"), colCusto = a.Coluna(cabPedidos, "custo"),
                colEntrega = a.Coluna(cabPedidos, "data de entrega"), colPos = a.Coluna(cabPedidos, "pos-venda");

            for (var linha = cabPedidos + 1; linha <= a.UltimaLinha; linha++)
            {
                var nomeCliente = a.Texto(linha, colCli);
                var data = a.Data(linha, colData);
                var produto = a.Texto(linha, colProd);
                var valor = a.Numero(linha, colValor);
                if (nomeCliente is null && data is null && produto is null && valor is null) continue; // linha vazia

                if (nomeCliente is null) { r.Avisos.Add($"Pedidos, linha {linha}: sem nome da cliente — não importado."); continue; }
                if (data is null) { r.Avisos.Add($"Pedidos, linha {linha} ({nomeCliente}): sem data do pedido — não importado."); continue; }
                if (valor is null or < 0) { r.Avisos.Add($"Pedidos, linha {linha} ({nomeCliente}): valor vazio ou inválido — não importado."); continue; }

                var numero = a.Numero(linha, colNum) is { } n && n > 0 && n == Math.Floor(n) && n < int.MaxValue ? (int)n : (int?)null;
                var valorPedido = Math.Round(valor.Value, 2);
                var custo = a.Numero(linha, colCusto) is { } c ? Math.Round(c, 2) : (decimal?)null;
                var entrega = a.Data(linha, colEntrega) ?? data.Value;
                var nomeProduto = Cortar(produto, 120) ?? "(produto não informado)";
                var observacao = Cortar(Juntar(" ",
                    numero is null ? $"{MarcaImportacao}." : $"{MarcaImportacao} (pedido nº {numero}).",
                    Rotulo("Categoria(s)", a.Texto(linha, colCat), "."),
                    Rotulo("Pós-venda", a.Texto(linha, colPos), ".")), 500)!;

                if (entrega.Date < data.Value.Date)
                    r.Avisos.Add($"Pedidos, linha {linha}" + (numero is null ? "" : $" (nº {numero})") +
                                 $": a entrega ({entrega:dd/MM/yyyy}) está antes da data do pedido ({data:dd/MM/yyyy}). Confira na planilha.");

                // Pedido que já veio da planilha: atualiza com o que mudou
                if (numero is not null && pedidosDaPlanilha.TryGetValue(numero.Value, out var existente))
                {
                    var clienteDoPedido = ObterCliente(nomeCliente, a.Texto(linha, colTel), data.Value, linha, clientesPorNome, primeiraCompra, r);
                    var mudancas = AtualizarPedido(existente, clienteDoPedido, data.Value, entrega, nomeProduto, valorPedido, custo, observacao, r, linha);
                    if (mudancas.Count > 0) r.PedidosAtualizados++; else r.PedidosJaImportados++;
                    r.Pedidos.Add(new LinhaPedidoImportado(linha, numero, data.Value, nomeCliente, nomeProduto, valorPedido, custo, JaExiste: true, mudancas));
                    continue;
                }

                // Planilha sem nº (ou pedido antigo sem a marca): reconhece pelo trio cliente + data + valor
                if (!chavesPedidos.Add(ChavePedido(nomeCliente, data.Value, valorPedido)))
                {
                    r.PedidosJaImportados++;
                    r.Pedidos.Add(new LinhaPedidoImportado(linha, numero, data.Value, nomeCliente, nomeProduto, valorPedido, custo, JaExiste: true));
                    continue;
                }

                var cliente = ObterCliente(nomeCliente, a.Texto(linha, colTel), data.Value, linha, clientesPorNome, primeiraCompra, r);
                var pedido = new Pedido
                {
                    Cliente = cliente, // o EF preenche o ClienteId ao gravar (também para cliente novo)
                    DataPedido = data.Value,
                    DataEntrega = entrega,
                    Status = StatusPelaEntrega(entrega),
                    Historico = true, // pedido antigo: nunca dá baixa no estoque
                    CondicaoPagamento = CondicaoPagamento.Antecipado,
                    FormaEntrega = FormaEntrega.Retirada,
                    CustoInformado = custo,
                    Observacoes = observacao,
                    Itens =
                    [
                        new ItemPedido
                        {
                            Produto = nomeProduto,
                            ProdutoId = produtosPorNome.TryGetValue(LeitorExcel.Normalizar(nomeProduto), out var produtoId) ? produtoId : null,
                            Quantidade = 1,
                            PrecoUnitario = valorPedido // o valor da planilha é o total do pedido
                        }
                    ]
                };

                // Venda paga: registra o recebimento na data do pedido (a planilha não diz a forma)
                if (valorPedido > 0)
                    pedido.Pagamentos.Add(PagamentoImportado(data.Value, valorPedido));

                // Mantém o número da planilha quando ele está livre no sistema
                if (numero is not null && idsUsados.Add(numero.Value))
                {
                    pedido.Id = numero.Value;
                    pedidosDaPlanilha[numero.Value] = pedido; // o mesmo nº repetido mais abaixo na planilha não duplica
                }
                else if (numero is not null)
                    r.Avisos.Add($"Pedidos, linha {linha}: o nº {numero} já é de um pedido feito no sistema — o pedido de {nomeCliente} ganhou outro número.");

                novosPedidos.Add(pedido);
                r.PedidosNovos++;
                r.ValorPedidos += valorPedido;
                r.CustoPedidos += custo ?? 0;
                if (r.PrimeiroPedido is null || data < r.PrimeiroPedido) r.PrimeiroPedido = data;
                if (r.UltimoPedido is null || data > r.UltimoPedido) r.UltimoPedido = data;
                r.Pedidos.Add(new LinhaPedidoImportado(linha, numero, data.Value, nomeCliente, nomeProduto, valorPedido, custo, JaExiste: false));
            }
        }

        // Pedidos sem número livre ganham os próximos números depois do maior (evita choque de numeração ao gravar)
        var proximo = idsUsados.Count == 0 ? 1 : idsUsados.Max() + 1;
        foreach (var pedido in novosPedidos.Where(p => p.Id == 0))
            pedido.Id = proximo++;

        db.Pedidos.AddRange(novosPedidos);

        // ---------- 5. Gravar (ou não, se for só a prévia) ----------
        if (!simular)
            await db.SaveChangesAsync(); // tudo de uma vez: se der erro, nada fica gravado pela metade

        return r;
    }

    // ======================================================================
    // Atualizar o que já existe
    // ======================================================================

    /// <summary>Dados de uma linha da aba Clientes.</summary>
    private record DadosCliente(string Telefone, string? Bairro, string? Cidade, DateTime? Aniversario,
                                string? Filhos, string? ComoConheceu, string? Observacao)
    {
        /// <summary>"Retirada" ou "Presente" na coluna Bairro não é bairro: é como a cliente recebe.</summary>
        public bool Retira => LeitorExcel.Normalizar(Bairro) is "retirada" or "presente";
        public bool RetiraNoAtelier => LeitorExcel.Normalizar(Bairro) == "retirada";
    }

    /// <summary>
    /// Atualiza a cliente com o que mudou na planilha. Só troca campos que a planilha preenche
    /// (nunca apaga um dado do sistema por estar vazio na planilha). Devolve a lista do que mudou.
    /// </summary>
    private static List<string> AtualizarCliente(Cliente cliente, DadosCliente d)
    {
        var mudancas = new List<string>();

        if (d.Telefone != "" && d.Telefone != cliente.Telefone)
        {
            mudancas.Add($"telefone: {Ou(cliente.Telefone)} → {d.Telefone}");
            cliente.Telefone = d.Telefone;
        }

        // Bairro: só troca se o endereço do sistema estiver vazio ou for só um bairro (sem número).
        // Assim um endereço completo digitado no sistema ("Rua X, 60") não é trocado pelo bairro da planilha.
        var bairro = Cortar(d.Bairro, 200);
        if (!d.Retira && bairro is not null && bairro != cliente.Endereco &&
            (string.IsNullOrWhiteSpace(cliente.Endereco) || !cliente.Endereco.Any(char.IsDigit)))
        {
            mudancas.Add($"bairro: {Ou(cliente.Endereco)} → {bairro}");
            cliente.Endereco = bairro;
        }

        if (d.Cidade is not null && d.Cidade != cliente.Cidade)
        {
            mudancas.Add($"cidade: {Ou(cliente.Cidade)} → {d.Cidade}");
            cliente.Cidade = d.Cidade;
        }

        if (d.Aniversario is { } aniversario && aniversario.Date != cliente.Aniversario?.Date)
        {
            mudancas.Add($"aniversário: {Ou(cliente.Aniversario?.ToString("dd/MM/yyyy"))} → {aniversario:dd/MM/yyyy}");
            cliente.Aniversario = aniversario;
        }

        // Observações: troca só as linhas "Filhos:" e "Como conheceu:" e acrescenta o que faltar;
        // o que a Dani escreveu no sistema continua lá
        var linhas = (cliente.Observacoes ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToList();
        TrocarLinha(linhas, "Filhos", d.Filhos, mudancas, "filhos");
        TrocarLinha(linhas, "Como conheceu", d.ComoConheceu, mudancas, "como conheceu");
        if (!string.IsNullOrWhiteSpace(d.Observacao) && !linhas.Any(l => l.Contains(d.Observacao.Trim())))
        {
            linhas.Insert(0, d.Observacao.Trim());
            mudancas.Add($"observação: {d.Observacao.Trim()}");
        }
        if (d.RetiraNoAtelier && !linhas.Contains("Costuma retirar no atelier."))
        {
            linhas.Add("Costuma retirar no atelier.");
            mudancas.Add("costuma retirar no atelier");
        }
        var observacoes = Cortar(string.Join("\n", linhas), 500);
        if (observacoes != cliente.Observacoes && mudancas.Count > 0)
            cliente.Observacoes = observacoes;

        return mudancas;
    }

    /// <summary>Troca (ou acrescenta) a linha "Rótulo: valor" das observações.</summary>
    private static void TrocarLinha(List<string> linhas, string rotulo, string? valor, List<string> mudancas, string nome)
    {
        if (string.IsNullOrWhiteSpace(valor)) return;
        var nova = $"{rotulo}: {valor.Trim()}";
        var indice = linhas.FindIndex(l => l.StartsWith(rotulo + ":", StringComparison.OrdinalIgnoreCase));
        if (indice >= 0 && linhas[indice] == nova) return;

        if (indice >= 0)
        {
            mudancas.Add($"{nome}: {linhas[indice][(rotulo.Length + 1)..].Trim()} → {valor.Trim()}");
            linhas[indice] = nova;
        }
        else
        {
            mudancas.Add($"{nome}: {valor.Trim()}");
            linhas.Add(nova);
        }
    }

    /// <summary>
    /// Atualiza um pedido que veio da planilha com o que mudou: cliente, data, entrega, produto, valor, custo,
    /// categoria e pós-venda. Se a Dani mexeu no pedido pelo sistema (mais de um item, pagamentos lançados à mão),
    /// essa parte não é trocada e aparece um aviso. Devolve a lista do que mudou.
    /// </summary>
    private static List<string> AtualizarPedido(Pedido pedido, Cliente cliente, DateTime data, DateTime entrega, string produto,
                                                decimal valor, decimal? custo, string observacao, ResultadoImportacao r, int linha)
    {
        var mudancas = new List<string>();
        var numero = NumeroDaPlanilha(pedido);

        if (LeitorExcel.Normalizar(pedido.Cliente?.Nome) != LeitorExcel.Normalizar(cliente.Nome))
        {
            mudancas.Add($"cliente: {Ou(pedido.Cliente?.Nome)} → {cliente.Nome}");
            pedido.Cliente = cliente;
        }

        if (pedido.DataPedido.Date != data.Date)
        {
            mudancas.Add($"data do pedido: {pedido.DataPedido:dd/MM/yyyy} → {data:dd/MM/yyyy}");
            foreach (var pagamento in pedido.Pagamentos.Where(PagamentoDaImportacao).Where(p => p.Data.Date == pedido.DataPedido.Date))
                pagamento.Data = data;
            pedido.DataPedido = data;
        }

        if (pedido.DataEntrega.Date != entrega.Date)
        {
            mudancas.Add($"entrega: {pedido.DataEntrega:dd/MM/yyyy} → {entrega:dd/MM/yyyy}");
            pedido.DataEntrega = entrega;
            if (pedido.Status is StatusPedido.Entregue or StatusPedido.EmProducao)
                pedido.Status = StatusPelaEntrega(entrega);
        }

        // Produto e valor: só quando o pedido continua com um item só (como foi importado)
        if (pedido.Itens.Count == 1)
        {
            var item = pedido.Itens[0];
            if (item.Produto != produto)
            {
                mudancas.Add($"produto: {item.Produto} → {produto}");
                item.Produto = produto;
            }
            if (item.Subtotal != valor)
            {
                mudancas.Add($"valor: {item.Subtotal:C} → {valor:C}");
                item.Quantidade = 1;
                item.PrecoUnitario = valor;
                AcertarPagamento(pedido, data, valor, r, linha, numero);
            }
        }
        else if (pedido.ValorItens != valor || pedido.Itens.All(i => i.Produto != produto))
            r.Avisos.Add($"Pedidos, linha {linha} (nº {numero}): o pedido foi alterado no sistema (tem {pedido.Itens.Count} itens), " +
                         "então o produto e o valor da planilha não foram aplicados. Confira o pedido.");

        if (pedido.CustoInformado != custo)
        {
            mudancas.Add($"custo: {Ou(pedido.CustoInformado?.ToString("C"))} → {Ou(custo?.ToString("C"))}");
            pedido.CustoInformado = custo;
        }

        // Observações: a 1ª linha é a da importação (nº, categoria, pós-venda); as outras são do sistema (ex.: prazo alterado)
        var linhas = (pedido.Observacoes ?? "").Split('\n').ToList();
        if (linhas[0].TrimEnd('\r') != observacao)
        {
            mudancas.Add("categoria / pós-venda");
            linhas[0] = observacao;
            pedido.Observacoes = Cortar(string.Join("\n", linhas), 500);
        }

        return mudancas;
    }

    /// <summary>
    /// O valor mudou: acerta o pagamento lançado pela importação (o pedido da planilha entra pago).
    /// Pagamentos lançados à mão no sistema não são mexidos.
    /// </summary>
    private static void AcertarPagamento(Pedido pedido, DateTime data, decimal valor, ResultadoImportacao r, int linha, int? numero)
    {
        var daImportacao = pedido.Pagamentos.Where(PagamentoDaImportacao).ToList();
        if (pedido.Pagamentos.Count != daImportacao.Count || daImportacao.Count > 1)
        {
            r.Avisos.Add($"Pedidos, linha {linha} (nº {numero}): o valor mudou, mas o pedido tem pagamentos lançados no sistema. Confira o que falta receber.");
            return;
        }

        var pagamento = daImportacao.SingleOrDefault();
        if (valor <= 0 && pagamento is not null)
            pedido.Pagamentos.Remove(pagamento);   // virou cortesia
        else if (valor > 0 && pagamento is null)
            pedido.Pagamentos.Add(PagamentoImportado(data, valor));
        else if (pagamento is not null)
            pagamento.Valor = valor;
    }

    // ======================================================================
    // Ajudantes
    // ======================================================================

    /// <summary>A cliente do pedido: a que já existe (pelo nome) ou uma nova, só com o nome e o telefone.</summary>
    private Cliente ObterCliente(string nome, string? telefone, DateTime data, int linha,
                                 Dictionary<string, Cliente> clientesPorNome, Dictionary<string, DateTime> primeiraCompra, ResultadoImportacao r)
    {
        var chave = LeitorExcel.Normalizar(nome);
        if (clientesPorNome.TryGetValue(chave, out var cliente)) return cliente;

        cliente = new Cliente
        {
            Nome = Cortar(nome, 100)!,
            Telefone = FormatarTelefone(telefone),
            Observacoes = "Cadastrada pela importação dos pedidos: complete os dados.",
            CadastradoEm = primeiraCompra.TryGetValue(chave, out var desde) ? desde : data
        };
        db.Clientes.Add(cliente);
        clientesPorNome[chave] = cliente;
        r.ClientesCriadosPeloPedido++;
        r.Avisos.Add($"Pedidos, linha {linha}: {nome} não estava na aba de clientes — cadastrada só com o nome.");
        return cliente;
    }

    /// <summary>Nº da planilha anotado nas observações do pedido importado, ou null (pedido feito no sistema).</summary>
    private static int? NumeroDaPlanilha(Pedido pedido) =>
        pedido.Observacoes is { } obs && NumeroImportado.Match(obs) is { Success: true } m && int.TryParse(m.Groups[1].Value, out var n) ? n : null;

    private static Pagamento PagamentoImportado(DateTime data, decimal valor) => new()
    {
        Data = data,
        Valor = valor,
        Forma = FormaPagamento.Pix,
        Observacao = $"{MarcaImportacao} (forma de pagamento não informada)"
    };

    private static bool PagamentoDaImportacao(Pagamento p) => p.Observacao?.StartsWith(MarcaImportacao) == true;

    private static StatusPedido StatusPelaEntrega(DateTime entrega) =>
        entrega.Date <= DateTime.Today ? StatusPedido.Entregue : StatusPedido.EmProducao;

    private static string ChavePedido(string? cliente, DateTime data, decimal valor) =>
        $"{LeitorExcel.Normalizar(cliente)}|{data:yyyyMMdd}|{valor:0.00}";

    private static string Ou(string? texto) => string.IsNullOrWhiteSpace(texto) ? "(vazio)" : texto;

    /// <summary>"16997785142" → "(16) 99778-5142". Se não tiver 10 ou 11 dígitos, guarda os números como vieram.</summary>
    public static string FormatarTelefone(string? texto)
    {
        var d = new string((texto ?? "").Where(char.IsDigit).ToArray());
        if (d.Length > 11 && d.StartsWith("55")) d = d[2..]; // tira o +55
        return d.Length switch
        {
            11 => $"({d[..2]}) {d[2..7]}-{d[7..]}",
            10 => $"({d[..2]}) {d[2..6]}-{d[6..]}",
            _ => d.Length > 20 ? d[..20] : d
        };
    }

    private static string? Rotulo(string rotulo, string? valor, string final = "") =>
        string.IsNullOrWhiteSpace(valor) ? null : $"{rotulo}: {valor.Trim()}{final}";

    private static string? Juntar(string separador, params string?[] partes)
    {
        var texto = string.Join(separador, partes.Where(p => !string.IsNullOrWhiteSpace(p)));
        return texto == "" ? null : texto;
    }

    private static string? Cortar(string? texto, int maximo) =>
        string.IsNullOrWhiteSpace(texto) ? null : texto.Trim() is var t && t.Length > maximo ? t[..maximo] : texto.Trim();
}

/// <summary>Resumo da importação (ou da prévia).</summary>
public class ResultadoImportacao
{
    public bool Simulacao { get; set; }
    public string? AbaClientes { get; set; }
    public string? AbaPedidos { get; set; }

    public int ClientesNovos { get; set; }
    public int ClientesAtualizados { get; set; }
    public int ClientesExistentes { get; set; }
    public int ClientesCriadosPeloPedido { get; set; }

    public int PedidosNovos { get; set; }
    public int PedidosAtualizados { get; set; }
    public int PedidosJaImportados { get; set; }
    public decimal ValorPedidos { get; set; }
    public decimal CustoPedidos { get; set; }
    public DateTime? PrimeiroPedido { get; set; }
    public DateTime? UltimoPedido { get; set; }

    public List<string> Avisos { get; set; } = [];
    public List<LinhaClienteImportado> Clientes { get; set; } = [];
    public List<LinhaPedidoImportado> Pedidos { get; set; } = [];

    public bool TemAlgoParaImportar =>
        ClientesNovos + ClientesCriadosPeloPedido + ClientesAtualizados + PedidosNovos + PedidosAtualizados > 0;
}

/// <summary>Linha da aba Clientes na prévia. Mudancas: o que será (ou foi) atualizado numa cliente que já existia.</summary>
public record LinhaClienteImportado(int Linha, string Nome, string Telefone, string? Cidade, bool JaExiste,
                                    IReadOnlyList<string>? Mudancas = null)
{
    public bool Atualizada => Mudancas is { Count: > 0 };
}

/// <summary>Linha da aba Pedidos na prévia. Mudancas: o que será (ou foi) atualizado num pedido que já veio da planilha.</summary>
public record LinhaPedidoImportado(int Linha, int? Numero, DateTime Data, string Cliente, string Produto, decimal Valor, decimal? Custo,
                                   bool JaExiste, IReadOnlyList<string>? Mudancas = null)
{
    public bool Atualizado => Mudancas is { Count: > 0 };
}
