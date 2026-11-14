# Dani Daoud • Gestão do Atelier

Sistema de gestão **interno**, só para a Dani, que substitui o papel, as listas do WhatsApp e a lousa.
Foi feito em ASP.NET Core MVC (.NET 10) com banco SQLite e pensado para uso no **computador**.

## Tecnologias

- ASP.NET Core MVC (.NET 10) com Razor Views
- Entity Framework Core + SQLite
- Bootstrap 5 e Bootstrap Icons
- Chart.js (gráfico do relatório) e ViaCEP (busca de endereço pelo CEP)

## Telas

| Tela | O que faz |
|---|---|
| **Login** | Acesso com usuário e senha (a senha fica guardada com hash PBKDF2) |
| **Painel** | Resumo do dia: atrasados, prontos para entregar, em produção, orçamentos, quanto falta receber, materiais para comprar e totais do mês |
| **Pedidos** | Lista com filtros (em aberto, atrasados, por status, a receber) e busca por cliente, produto ou personalização |
| **Novo/Editar pedido** | Cliente, data do pedido, prazo, **vários itens** (produto, quantidade, personalização, preço), **materiais utilizados** (do estoque, com quantidade), **entrega ou retirada** com endereço, condição de pagamento e status |
| **Detalhes do pedido** | Linha do tempo, itens, dados da entrega, **recebimentos** (entrada, restante...), mensagem pronta no WhatsApp |
| **Clientes** | Cadastro com WhatsApp, CPF (validado), CEP (preenche o endereço automaticamente pelo ViaCEP), endereço, aniversário, observações e marcação de **cliente recorrente**; histórico e quanto cada cliente deve |
| **Estoque** | Materiais controlados por **unidade, peso (kg) ou metragem (m)**, com decimais; preço informado **pelo valor unitário** (calcula o total) **ou pelo valor total** (calcula o unitário); alertas "comprar" e "esgotado"; entrada (+) e saída (−) |
| **Histórico do estoque** | Todas as entradas e saídas de cada material (cadastro, compra, uso avulso, ajuste, baixa e devolução de pedido), com data, quantidade, saldo, valor e pedido relacionado; filtros por material, tipo e período |
| **Relatório do mês** | Vendido, recebido, custo dos materiais usados, sobra estimada, ticket médio, recebimentos por forma de pagamento, produtos mais vendidos, melhores clientes, materiais mais usados e gráfico dos últimos 6 meses; pode ser impresso ou salvo em PDF |

## Regras de pagamento do atelier (aplicadas pelo sistema)

| Condição | Regra |
|---|---|
| **Antecipado** (padrão) | Itens personalizados: pagamento total antes de começar. O sistema **não deixa sair do Orçamento** (para "Elaboração de arte") enquanto faltar dinheiro. |
| **50% + 50%** | Pedidos grandes: precisa da entrada de 50% para começar a arte. Os outros 50% são recebidos na entrega. |
| **Pagar depois** | Só para clientes marcados como **recorrentes**. Não bloqueia a produção, e o valor aparece em "A receber" no painel. |

Para cliente que **não é recorrente**, o sistema também **não deixa cadastrar ou editar um pedido direto em "Elaboração de arte", "Em produção", "Pronto" ou "Entregue"** sem o pagamento exigido pela condição (100% ou a entrada de 50%).

## Baixa automática no estoque

- No pedido, a Dani informa os **materiais utilizados** e a quantidade de cada um.
- A baixa só acontece quando o pedido **entra em "Em produção"**, pelo botão de avançar etapa ou salvando o pedido nessa etapa. Antes disso, nas etapas Orçamento e Elaboração de arte, o estoque não muda.
- Se faltar material, o sistema **não deixa** passar para "Em produção" e mostra o que falta (ex.: "Elástico: precisa 2 m, tem 0,5 m").
- Se a lista de materiais for alterada depois da baixa, o estoque é **ajustado** (devolve o que tinha saído e baixa a lista nova).
- Se o pedido voltar para Orçamento/Arte ou for **excluído**, os materiais **voltam** para o estoque. Se for **cancelado** depois da produção, continuam fora (já foram usados).
- A tela do pedido mostra o **custo estimado dos materiais** e quanto sobra do valor do pedido.

## Relatório do mês: como os números são calculados

| Número | Cálculo |
|---|---|
| Vendido | Soma dos pedidos **feitos no mês** que saíram do Orçamento e não foram cancelados |
| Recebido | Soma dos pagamentos com **data no mês** (de qualquer pedido) |
| Custo dos materiais | Baixas de pedido − devoluções no mês (quantidade × valor unitário na época) |
| Sobra estimada | Vendido − custo dos materiais (não inclui outros gastos) |
| Compras de material | Entradas manuais + quantidade inicial de materiais cadastrados no mês |
| Ticket médio | Vendido ÷ número de pedidos confirmados |

## Como rodar (Visual Studio)

1. Abra **`DaniGestao.sln`**.
2. Aguarde o Visual Studio restaurar o pacote NuGet `Microsoft.EntityFrameworkCore.Sqlite`.
3. Aperte **F5**. O sistema abre em `https://localhost:7180` direto na tela de login.

**Login inicial:** usuário `dani` e senha `papelaria123`. Troque a senha em **Alterar senha**, no menu.

> Pelo terminal: `cd DaniGestao` e depois `dotnet run`.

## Banco de dados

- **SQLite**: o arquivo `dani-gestao.db` é criado sozinho na pasta `DaniGestao` na primeira execução.
- Rodando pelo Visual Studio (modo *Development*), o sistema carrega **dados fictícios** de clientes, pedidos e materiais, úteis para os prints do relatório. Para começar vazio, mude `CarregarDadosDeExemplo` para `false` em `appsettings.Development.json` e apague o `dani-gestao.db`.
- O banco é criado com `EnsureCreated()`. Colunas e tabelas novas de versões mais recentes (CPF, CEP, valor e medida do material, materiais do pedido, histórico do estoque) são acrescentadas automaticamente na inicialização por `DbInicializador.AtualizarEsquema`, **sem apagar os dados**.

## Modelagem de dados

```
Cliente  (Id, Nome, Telefone, Cpf, Email, Cep, Endereco, Cidade, Aniversario, Recorrente, Observacoes, CadastradoEm)
   │ 1
   │
   │ N
Pedido   (Id, ClienteId, DataPedido, DataEntrega, FormaEntrega, EnderecoEntrega,
          CondicaoPagamento, Status, Observacoes, EstoqueBaixado)
   │ 1                              │ 1
   │ N                              │ N
ItemPedido (Id, PedidoId, Produto,  Pagamento (Id, PedidoId, Data, Valor,
            Quantidade,              Forma, Observacao)
            Personalizacao,
            PrecoUnitario)

Material (Id, Nome, Categoria, TipoMedida, QuantidadeAtual, QuantidadeMinima, ValorUnitario, Observacoes, AtualizadoEm)
PedidoMaterial (Id, PedidoId, MaterialId, Quantidade)   → materiais usados em cada pedido (Pedido N ── N Material)
MovimentacaoEstoque (Id, MaterialId, Data, Tipo, Quantidade, SaldoDepois, ValorUnitario, PedidoId, Observacao)
                                                        → histórico de entradas e saídas (Material 1 ── N)
Usuario  (Id, Nome, Login, SenhaHash)
```

Valores **calculados** (não ficam no banco): total do pedido = soma de quantidade × preço dos itens; valor pago = soma dos pagamentos; falta = total − pago; entrada necessária = depende da condição (100%, 50% ou 0%).

**Status do pedido:** Orçamento → Elaboração de arte → Em produção → Pronto → Entregue (ou Cancelado).

## Estrutura

```
DaniGestao/
├── Program.cs              → configuração (banco, login, cultura pt-BR, rotas)
├── appsettings.json        → conexão do banco e usuário inicial
├── Models/                 → Cliente, Pedido, ItemPedido, Pagamento, Material, PedidoMaterial,
│                             MovimentacaoEstoque, Usuario, enums e validações (CPF/CEP)
├── Data/                   → PapelariaContext (EF Core) e DbInicializador (dados iniciais
│                             e atualização do banco sem perder dados)
├── Servicos/               → SenhaHelper (hash da senha), WhatsApp (links com mensagem pronta)
│                             e HistoricoEstoque (registro das movimentações)
├── Controllers/            → Conta, Painel, Pedidos, Clientes, Estoque, Relatorios
├── Views/                  → telas (Razor + Bootstrap 5)
└── wwwroot/                → css/site.css, js/site.js, js/pedido-form.js
```

## Identidade visual

Paleta em tons de **lilás**, definida em variáveis no topo de `wwwroot/css/site.css`:

| Variável | Cor | Uso |
|---|---|---|
| `--lilas` | `#9C6DA5` | Botões principais, menu ativo, marca |
| `--lilas-escuro` | `#784890` | Títulos em destaque, ícones, hover |
| `--lilas-claro` | `#E6D5EC` | Fundos suaves, cabeçalhos de tabela |
| `--lilas-profundo` | `#4E2A5E` | Menu lateral (degradê) e títulos |
| `--ink` | `#2B2230` | Texto |
| `--perigo` | `#B9545B` | Atrasados, esgotados e erros |

Fontes: Fraunces (títulos), DM Sans (texto) e Caveat (detalhes manuscritos). Gráficos com Chart.js.
