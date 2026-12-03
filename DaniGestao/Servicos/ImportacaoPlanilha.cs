using DaniGestao.Data;
using DaniGestao.Models;
using Microsoft.EntityFrameworkCore;

namespace DaniGestao.Servicos;

/// <summary>
/// Importa clientes e pedidos antigos da planilha de controle da Dani (abas "Clientes" e "Pedidos").
/// As abas e colunas são achadas pelo título do cabeçalho, então a ordem das colunas pode mudar.
///
/// Regras:
///  • Cliente que já existe (mesmo nome) não é duplicado nem alterado.
///  • Todo pedido importado entra como "Pedido antigo" (Historico = true): não mexe no estoque.
///  • Pedido já importado (mesma cliente, mesma data e mesmo valor) é pulado — dá para importar de novo sem duplicar.
///  • Com simular = true faz tudo, mas não grava nada (é a prévia mostrada antes de confirmar).
/// </summary>
public class ImportacaoPlanilha(PapelariaContext db)
{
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

        var pedidosExistentes = await db.Pedidos.Include(p => p.Cliente).Include(p => p.Itens).AsSplitQuery().ToListAsync();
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
                var telefone = FormatarTelefone(a.Texto(linha, colTel));

                if (clientesPorNome.ContainsKey(chave))
                {
                    r.ClientesExistentes++;
                    r.Clientes.Add(new LinhaClienteImportado(linha, nome, telefone, a.Texto(linha, colCidade), JaExiste: true));
                    continue;
                }

                var bairro = a.Texto(linha, colBairro);
                var retira = LeitorExcel.Normalizar(bairro) is "retirada" or "presente"; // não é bairro, é como recebe
                var obs = Juntar("\n",
                    a.Texto(linha, colObs),
                    Rotulo("Filhos", a.Texto(linha, colFilhos)),
                    Rotulo("Como conheceu", a.Texto(linha, colOrigem)),
                    LeitorExcel.Normalizar(bairro) == "retirada" ? "Costuma retirar no atelier." : null);

                var cliente = new Cliente
                {
                    Nome = Cortar(nome, 100)!,
                    Telefone = telefone,
                    Endereco = retira ? null : Cortar(bairro, 200),
                    Cidade = Cortar(a.Texto(linha, colCidade), 60),
                    Aniversario = a.Data(linha, colAniv),
                    Observacoes = Cortar(obs, 500),
                    CadastradoEm = primeiraCompra.TryGetValue(chave, out var desde) ? desde : DateTime.Now
                };
                if (telefone == "") r.Avisos.Add($"Clientes, linha {linha}: {nome} está sem telefone. Complete depois no cadastro.");

                db.Clientes.Add(cliente);
                clientesPorNome[chave] = cliente;
                r.ClientesNovos++;
                r.Clientes.Add(new LinhaClienteImportado(linha, nome, telefone, cliente.Cidade, JaExiste: false));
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
                var chave = ChavePedido(nomeCliente, data.Value, valorPedido);

                if (!chavesPedidos.Add(chave))
                {
                    r.PedidosJaImportados++;
                    r.Pedidos.Add(new LinhaPedidoImportado(linha, numero, data.Value, nomeCliente, produto ?? "", valorPedido, custo, JaExiste: true));
                    continue;
                }

                // Cliente que está nos pedidos mas não na aba de clientes: cadastra só com o nome (e o telefone, se tiver)
                var chaveCliente = LeitorExcel.Normalizar(nomeCliente);
                if (!clientesPorNome.TryGetValue(chaveCliente, out var cliente))
                {
                    cliente = new Cliente
                    {
                        Nome = Cortar(nomeCliente, 100)!,
                        Telefone = FormatarTelefone(a.Texto(linha, colTel)),
                        Observacoes = "Cadastrada pela importação dos pedidos: complete os dados.",
                        CadastradoEm = primeiraCompra.TryGetValue(chaveCliente, out var desde) ? desde : data.Value
                    };
                    db.Clientes.Add(cliente);
                    clientesPorNome[chaveCliente] = cliente;
                    r.ClientesCriadosPeloPedido++;
                    r.Avisos.Add($"Pedidos, linha {linha}: {nomeCliente} não estava na aba de clientes — cadastrada só com o nome.");
                }

                var entrega = a.Data(linha, colEntrega) ?? data.Value;
                var nomeProduto = Cortar(produto, 120) ?? "(produto não informado)";

                var pedido = new Pedido
                {
                    Cliente = cliente, // o EF preenche o ClienteId ao gravar (também para cliente novo)
                    DataPedido = data.Value,
                    DataEntrega = entrega,
                    Status = entrega.Date <= DateTime.Today ? StatusPedido.Entregue : StatusPedido.EmProducao,
                    Historico = true, // pedido antigo: nunca dá baixa no estoque
                    CondicaoPagamento = CondicaoPagamento.Antecipado,
                    FormaEntrega = FormaEntrega.Retirada,
                    CustoInformado = custo,
                    Observacoes = Cortar(Juntar(" ",
                        numero is null ? "Importado da planilha." : $"Importado da planilha (pedido nº {numero}).",
                        Rotulo("Categoria(s)", a.Texto(linha, colCat), "."),
                        Rotulo("Pós-venda", a.Texto(linha, colPos), ".")), 500),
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
                    pedido.Pagamentos.Add(new Pagamento
                    {
                        Data = data.Value,
                        Valor = valorPedido,
                        Forma = FormaPagamento.Pix,
                        Observacao = "Importado da planilha (forma de pagamento não informada)"
                    });

                // Mantém o número da planilha quando ele está livre no sistema
                if (numero is not null && idsUsados.Add(numero.Value))
                    pedido.Id = numero.Value;
                else if (numero is not null)
                    r.Avisos.Add($"Pedidos, linha {linha}: o nº {numero} já existe no sistema — o pedido de {nomeCliente} ganhou outro número.");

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

    // ---------- Ajudantes ----------

    private static string ChavePedido(string? cliente, DateTime data, decimal valor) =>
        $"{LeitorExcel.Normalizar(cliente)}|{data:yyyyMMdd}|{valor:0.00}";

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
    public int ClientesExistentes { get; set; }
    public int ClientesCriadosPeloPedido { get; set; }

    public int PedidosNovos { get; set; }
    public int PedidosJaImportados { get; set; }
    public decimal ValorPedidos { get; set; }
    public decimal CustoPedidos { get; set; }
    public DateTime? PrimeiroPedido { get; set; }
    public DateTime? UltimoPedido { get; set; }

    public List<string> Avisos { get; set; } = [];
    public List<LinhaClienteImportado> Clientes { get; set; } = [];
    public List<LinhaPedidoImportado> Pedidos { get; set; } = [];

    public bool TemAlgoParaImportar => ClientesNovos + ClientesCriadosPeloPedido + PedidosNovos > 0;
}

public record LinhaClienteImportado(int Linha, string Nome, string Telefone, string? Cidade, bool JaExiste);

public record LinhaPedidoImportado(int Linha, int? Numero, DateTime Data, string Cliente, string Produto, decimal Valor, decimal? Custo, bool JaExiste);
