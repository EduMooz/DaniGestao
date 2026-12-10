# Dani Daoud • Gestão do Atelier

Sistema de gestão **interno**, só para a Dani, que substitui o papel, as listas do WhatsApp e a lousa.
Foi feito em ASP.NET Core MVC (.NET 10) com banco SQLite e roda como **programa para Windows** (janela própria com WebView2).

## Tecnologias

- ASP.NET Core MVC (.NET 10) com Razor Views
- Entity Framework Core + SQLite (com Migrations)
- WinForms + WebView2 (janela do programa no Windows)
- Bootstrap 5 e Bootstrap Icons
- Chart.js (gráfico do relatório), html2pdf.js (orçamento em PDF) e ViaCEP (busca de endereço pelo CEP)
- xUnit (testes automáticos, projeto DaniGestao.Tests)

## Telas

| Tela | O que faz |
|---|---|
| **Login** | Acesso com usuário e senha (a senha fica guardada com hash PBKDF2) |
| **Agenda** | Calendário do mês com os pedidos pela **data de entrega**, cores por etapa, atrasados em vermelho, ícone de entrega/retirada, lista dos próximos 7 dias e **aniversários das clientes** (no calendário e na lista "Aniversários do mês", com o botão da mensagem de aniversário; dá para esconder) |
| **Painel** | Resumo do dia: **aniversariantes** (hoje e próximos 7 dias, com botão da mensagem de aniversário), atrasados, prontos para entregar, em produção, orçamentos, quanto falta receber, materiais para comprar e totais do mês |
| **Pedidos** | Lista com abas (em aberto, atrasados, por status, a receber), painel **Ordenar e filtrar** (ordem pelo **nº do pedido** ou pelo **nome da cliente A–Z / Z–A**; filtros por **prazo de entrega** — um dia ou um período —, **retirada ou entrega**, **entregue ou não entregue** e **pago / sem valor / não pago**) e busca por **número do pedido** (abre direto, em qualquer etapa: `190`, `#190`, `nº 190`), cliente, produto ou personalização. Ao **excluir** o último pedido, o número dele volta a ficar livre para o próximo |
| **Novo/Editar pedido** | Cliente, data do pedido, prazo, **vários itens** (produto do **catálogo** com o preço aplicado, quantidade, personalização e **adicionais**), **materiais utilizados calculados pela ficha** (ficha × quantidade) + materiais extras, **tempo previsto**, total e **valor no Pix**, **entrega ou retirada** com endereço e **valor do frete**, condição de pagamento, **taxa de urgência** (caixa de seleção, somada ao total) e status |
| **Detalhes do pedido** | Linha do tempo, **mudar a data de entrega** (fica anotado nas observações), **tempo de produção previsto × real**, itens e adicionais, dados da entrega, **recebimentos** (entrada, restante...), **fotos da arte** (referência, rascunhos, arte aprovada), **comprovantes de pagamento**, **foto final** (pedido entregue), materiais, mensagem pronta no WhatsApp |
| **Orçamento em PDF** | Documento A4 com a marca do atelier, itens, adicionais, total, condição de pagamento, prazo e arte aprovada; botão para **baixar o PDF** e abrir o WhatsApp da cliente com a mensagem pronta |
| **Clientes** | Cadastro com WhatsApp, **CPF ou CNPJ no mesmo campo** (o sistema descobre qual é pelo tamanho, valida o dígito verificador e aceita o CNPJ alfanumérico de 2026), CEP (preenche o endereço automaticamente pelo ViaCEP), endereço, aniversário, observações e marcação de **cliente fiel** (pode pagar depois) e **selo de cliente fiel** 👑 (coroa) a partir de 3 pedidos; histórico e quanto cada cliente deve |
| **Catálogo** | Produtos com **ficha de custo** (tempo de produção + materiais), **custo total, preço sugerido, preço aplicado, preço no Pix e markup real**, aviso quando o preço aplicado fica abaixo do sugerido; **adicionais** (incrementos, ex.: nome em dourado) — a Dani cadastra, edita, desativa e exclui |
| **Mensagens** | Textos prontos do WhatsApp para cada etapa do pedido (orçamento, arte, produção, pronto, entregue, cobrança), para o envio do orçamento em PDF e para o **aniversário**; variáveis como `{nome}`, `{produtos}`, `{total}`, `{data_entrega}` e prévia de como fica |
| **Precificação** | Salário desejado, dias e horas de trabalho, **custos fixos** (lista editável), % de lucro padrão, **tarifa bancária** (15%) e **taxa de urgência** (R$ 15,00); mostra mão de obra e custo fixo **por hora e por minuto** (igual à aba "Custos Fixos" da planilha) |
| **Estoque** | Insumos em **unidade (un), centímetro (cm) ou mililitro (ml)**, com decimais; opção **sem controle de estoque** para itens só de custo (impressão, embalagem média, frete); preço informado **pelo valor unitário** (calcula o total) **ou pelo valor total** (calcula o unitário); **frete da compra opcional** (dividido pela quantidade e somado ao custo de cada unidade); alertas "comprar" e "esgotado"; entrada (+) e saída (−) |
| **Histórico do estoque** | Todas as entradas e saídas de cada material (cadastro, compra, uso avulso, ajuste, baixa e devolução de pedido), com data, quantidade, saldo, valor e pedido relacionado; filtros por material, tipo e período |
| **Relatório do mês** | Vendido, recebido, custo dos materiais usados, sobra estimada, ticket médio, recebimentos por forma de pagamento, produtos mais vendidos, melhores clientes, materiais mais usados, **horas de produção** (previsto × horas do mês e real × previsto) e gráfico dos últimos 6 meses; pode ser impresso ou salvo em PDF |
| **Importar planilha** | Lê a **planilha de controle da Dani (.xlsx)**, abas **Clientes** e **Pedidos**, mostra uma **prévia** (o que entra, o que já existe, avisos) e, ao confirmar, faz um backup e cadastra as clientes e os **pedidos antigos** (sem baixa no estoque) |
| **Backup** | Backup **automático diário** (banco + fotos) numa pasta escolhida — OneDrive, Google Drive, pendrive ou Documentos; botões **Fazer backup agora**, **Baixar** e **Restaurar**; guarda os últimos 30; aviso no Painel quando falha ou passa de 3 dias sem backup |
| **Configurações** | Regras do atelier que a Dani muda sozinha, valendo na hora: **pedidos para virar cliente fiel** 👑, **validade do orçamento**, **prazo de entrega sugerido** no pedido novo, **dias das próximas entregas** na Agenda, **antecedência dos aniversários** no Painel, **aviso de backup atrasado** e **quantos backups guardar**; botão "Voltar ao padrão" |
| **Registro de alterações** | Tudo o que foi **criado, alterado ou excluído** (pedidos, pagamentos, fotos, clientes, estoque, catálogo, precificação, mensagens, senha), com **quem**, **quando** e **o quê** — campo por campo, "antes → depois"; também os logins e as importações. Filtros por período, tipo, ação e texto. Cada pedido mostra o seu **Histórico de alterações** na tela de detalhes |

## Ordenar e filtrar a lista de pedidos

No painel **Ordenar e filtrar** (acima da lista de pedidos):

- **Ordenar por:** prazo de entrega (padrão), nº do pedido (maior → menor ou menor → maior) ou nome da cliente (A → Z ou Z → A). Os nomes são comparados como no dicionário: "Ágata" fica no A e maiúscula/minúscula não muda nada.
- **Prazo de entrega:** preencha só o primeiro campo para **um dia**, ou os dois para um **período** (os dois dias entram).
- **Entrega:** retirada no atelier ou entrega.
- **Status:** entregue ou não entregue (o *não entregue* é o que ainda está em andamento; cancelado não entra).
- **Pagamento:** **pago** (nada a receber), **sem valor** (total R$ 0,00) ou **não pago** (falta receber algo, inclusive pago pela metade; cancelado não entra).
- Os filtros **se somam** com a busca e com a aba. Ao filtrar **sem ter clicado numa aba**, a lista mostra **todas as etapas**; se a aba contradiz o filtro (ex.: aba "Em aberto" + "Entregue"), vira "Todos".
- Tudo fica no endereço da página (`/Pedidos?ordem=nome-az&prazoDe=...`), então atualizar a página, trocar de aba ou voltar do pedido não perde os filtros. A regra está em `Servicos/FiltroPedidos.cs`.

## Regras de pagamento do atelier (aplicadas pelo sistema)

| Condição | Regra |
|---|---|
| **Antecipado** (padrão) | Itens personalizados: pagamento total antes de começar. O sistema **não deixa sair do Orçamento** (para "Elaboração de arte") enquanto faltar dinheiro. |
| **50% + 50%** | Pedidos grandes: precisa da entrada de 50% para começar a arte. Os outros 50% são recebidos na entrega. |
| **Pagar depois** | Só para clientes marcadas como **fiéis** no cadastro. Não bloqueia a produção, e o valor aparece em "A receber" no painel. |

Para cliente que **não está marcada como fiel**, o sistema também **não deixa cadastrar ou editar um pedido direto em "Elaboração de arte", "Em produção", "Pronto" ou "Entregue"** sem o pagamento exigido pela condição (100% ou a entrada de 50%).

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
| Vendido | Soma dos pedidos **feitos no mês** que saíram do Orçamento e não foram cancelados (inclui o frete) |
| Recebido | Soma dos pagamentos com **data no mês** (de qualquer pedido) |
| Custo dos materiais | Baixas de pedido − devoluções no mês (quantidade × custo unitário com frete, na época) |
| Sobra estimada | Vendido − fretes cobrados − custo dos materiais (não inclui outros gastos) |
| Compras de material | Entradas manuais + quantidade inicial de materiais cadastrados no mês |
| Ticket médio | Vendido ÷ número de pedidos confirmados |

## Precificação (mesma base da planilha da Dani)

As fórmulas são as mesmas da planilha de precificação que a Dani usava no Excel (abas "Custos Fixos", "Cadastro de Insumos" e "Precificação de Produtos").

**Valores do mês** (tela Precificação):

| Valor | Fórmula | Hoje |
|---|---|---|
| Horas trabalhadas/mês | dias × horas por dia | 22 × 8 = 176 h |
| Mão de obra/minuto | salário desejado ÷ (horas/mês × 60) | 2.000 ÷ 10.560 = R$ 0,1894 |
| Custo fixo/minuto | soma dos custos fixos ÷ (horas/mês × 60) | 3.654,79 ÷ 10.560 = R$ 0,3461 |

**Valor por unidade do insumo** = valor pago ÷ quantidade comprada (+ frete da compra ÷ quantidade, se tiver).

**Preço de um produto** (ficha de custo no catálogo, para UMA peça):

| Passo | Fórmula |
|---|---|
| Salário proporcional | tempo de produção (min) × mão de obra/minuto |
| Custo fixo proporcional | tempo de produção (min) × custo fixo/minuto |
| Materiais | soma de (valor por unidade × quantidade utilizada) |
| **Custo total da peça** | salário proporcional + custo fixo proporcional + materiais |
| Margem de lucro | custo ÷ (1 − % lucro) − custo |
| Preço final com lucro (**Pix**) | custo + margem |
| Preço de venda sugerido (**cartão**) | preço final ÷ (1 − tarifa bancária) — com 15%: ÷ 0,85 (depois da tarifa, sobra o preço final) |
| **Lote** (opcional) | a ficha tem o tempo e os materiais do lote inteiro; todos os valores acima são divididos pelo número de peças (preço por unidade) |
| Markup real | preço aplicado ÷ custo − 1 |

Conferência com a planilha (*ESPECIAL - Planner Literário*: 60 min, materiais R$ 61,22, lucro 30%): custo R$ 93,35 → Pix R$ 133,36 → cartão **R$ 156,89**.

- O **preço aplicado** (o que entra no pedido) é decidido pela Dani: o sistema sugere, mas não muda sozinho quando os custos mudam. O catálogo e a tela de Precificação avisam quando ele fica **abaixo do sugerido**.
- A quantidade utilizada aceita soma, como na planilha (ex.: `100+48+14+8+8`).
- **Lote:** para peças iguais feitas juntas (sacolinhas, caixinhas), informe em "Peças por lote" quantas saem do lote. Ex.: lote de 5 com preço de venda R$ 135,51 → **R$ 27,10** por unidade no cartão (R$ 115,18 ÷ 5 = R$ 23,04 no Pix). No pedido, cada unidade usa a parte dela dos materiais e do tempo.
- **Insumos sem controle de estoque** (impressão, embalagem média, frete) entram no custo, mas não dão baixa nem aparecem como "comprar". Os 163 insumos da planilha da Dani já vêm cadastrados assim (carregados uma única vez no banco); para controlar o estoque de um deles, basta editar e informar a quantidade. Os insumos novos são cadastrados manualmente no Estoque.
- No pedido, os **materiais da ficha** (quantidade da ficha × quantidade do item) entram sozinhos e são recalculados a cada vez que o pedido é salvo; materiais fora da ficha entram como **extras**. O **tempo previsto** é copiado da ficha; o **tempo real** é anotado nos detalhes do pedido e comparado no relatório do mês.
- Observação: na planilha, a linha "Salário" também está nos custos fixos, então o salário entra duas vezes (mão de obra + custo fixo). O sistema mantém igual; para mudar, basta remover a linha nos custos fixos.

## Catálogo e adicionais

- No pedido, o campo **Produto** sugere os produtos do catálogo; ao escolher um, o **preço aplicado** é preenchido (pode ser alterado) e os materiais da ficha entram no pedido.
- Cada item pode ter **adicionais do catálogo** (marcar) ou **adicionais avulsos** (escrever descrição e valor). O valor é somado ao preço de **cada unidade**.
- O pedido guarda uma **cópia** do nome e do preço: mudar ou excluir um produto/adicional do catálogo não altera pedidos já feitos.
- Produto ou adicional **inativo** some do formulário do pedido, mas continua no cadastro.

## Orçamento em PDF e fotos da arte

- Na tela do pedido, **Orçamento (PDF)** abre o documento. **Baixar PDF** gera o arquivo (html2pdf.js). Sem internet, use **Imprimir → Salvar como PDF**.
- **Enviar no WhatsApp com PDF**: o navegador gera o PDF e envia ao sistema, que o salva em `Documentos\Dani Gestão\Orçamentos`, **copia o arquivo para a área de transferência** (como o "Copiar" do Explorador, `Clipboard.SetFileDropList` numa thread STA) e abre a conversa da cliente com a mensagem pronta. Na conversa, **Ctrl+V** anexa o PDF e **Enter** envia. O link `wa.me` não aceita anexos; anexar sozinho só seria possível com a API paga do WhatsApp Business.
- Os dados do atelier no orçamento (nome, WhatsApp, Instagram, e-mail, cidade, chave Pix e validade) ficam na tela **Configurações → Dados do atelier** (antes ficavam no `appsettings.json`).
- **Fotos da arte**: JPG, PNG, WEBP, GIF ou PDF (até 10 MB cada), marcadas como referência, rascunho, arte aprovada ou outro. A arte aprovada aparece no orçamento.
- **Comprovantes de pagamento**: anexados pelo botão **Anexar** no cartão **Pagamento** (ou escolhendo "Comprovante de pagamento" no envio de fotos); ficam listados no próprio cartão Pagamento.
- **Foto final**: quando o pedido está **Entregue**, aparece o cartão **Foto final** para enviar a foto do produto pronto/entregue (o sistema recusa foto final em outra etapa).
- Os três usam a mesma galeria (`Views/Pedidos/_GaleriaArquivos.cshtml`, uma *partial view*) e o mesmo envio (`EnviarArquivos`); o que muda é o `TipoArquivo` (`Comprovante` e `FotoFinal` são novos — gravados como texto, sem mudar o banco).
- As fotos ficam na pasta `DaniGestao/Arquivos/pedidos/{número do pedido}`, **fora do `wwwroot`** (só abrem com login) e **fora do GitHub** (`.gitignore`). Ao excluir o pedido, a pasta é apagada.

## Histórico: vendas e compras de meses anteriores

Para a Dani ter os números dos meses de antes do sistema:

- **Pedido antigo:** no cadastro do pedido, marque **"Pedido antigo (só para histórico)"** e use a data do pedido real. Ele conta no relatório do mês dessa data (vendido, recebido, produtos e clientes), mas **não dá baixa nem confere o estoque de hoje** e não tem a regra de pagamento antecipado. O custo dos materiais dele no relatório vem da lista de materiais do pedido (ficha × quantidade). Aparece com a marca "histórico".
- **Compra com data:** no Estoque, o botão **Registrar compra** (ícone de sacola) lança uma compra com **data**, quantidade e valor pago. Com **"Só registrar o gasto"**, a compra entra em "Compras de material" do mês dela, sem somar ao estoque de hoje (para material que já foi usado). O cadastro de material novo também tem o campo **Data da compra**.
- No histórico do estoque, essas compras aparecem como **"Compra (só gasto)"**.

## Importar a planilha de clientes e pedidos

Menu **Importar planilha** (ou o botão nas telas de Pedidos e Clientes). O arquivo é lido pelo `LeitorExcel`, sem pacote extra: um `.xlsx` é um `.zip` com XML dentro, e as células com fórmula já trazem o último valor calculado pelo Excel.

- **Abas e colunas achadas pelo título** do cabeçalho (sem diferença de acento e maiúscula), então a ordem das colunas pode mudar. As colunas cinza (automáticas) são ignoradas.
- **Clientes:** nome, telefone (formatado como `(16) 99999-9999`), bairro (vai para o endereço; "Retirada" vira observação), cidade, aniversário, filhos e "como conheceu" (vão para as observações). A data de cadastro vira a data da **primeira compra**, para o "Novos clientes" do relatório bater com a época.
- **Pedidos:** cada linha vira um pedido **antigo** (`Historico = true`), **entregue**, com um item (o texto de "Produto(s)" e o valor total) e um **pagamento** na data do pedido. O **nº da planilha vira o nº do pedido** quando está livre. Categoria e pós-venda vão para as observações. O **custo** (material, frete e taxas) fica em `CustoInformado` e entra no **custo do mês** do relatório.
- **Sincronização (importar de novo depois de editar a planilha):**
  - **Cliente que já existe** (mesmo nome) é **atualizada** com o que a planilha preenche: telefone, cidade, aniversário, linhas "Filhos:" e "Como conheceu:" das observações e o bairro (só se o endereço do sistema estiver vazio ou for só um bairro, sem número — um endereço completo digitado no sistema é mantido). O que foi escrito à mão nas observações continua lá, e nada é apagado por estar vazio na planilha.
  - **Pedido que já veio da planilha** é reconhecido pelo **nº** anotado nas observações ("Importado da planilha (pedido nº 12)") e **atualizado**: cliente, data do pedido, entrega, produto, valor (o pagamento lançado pela importação acompanha), custo, categoria e pós-venda. Se o pedido foi mexido no sistema (mais de um item ou pagamentos lançados à mão), essa parte não é trocada e aparece um aviso.
  - **Pedidos feitos direto no sistema nunca são alterados** pela planilha. Linhas apagadas da planilha não apagam nada no sistema.
  - A **prévia** separa **novos**, **será atualizado** (com cada mudança, ex.: *telefone: (16) 99778-5142 → (16) 99447-7561*) e **sem mudança**, e avisa entregas com data antes do pedido.
- **Segurança:** primeiro só a **prévia** (nada é gravado); ao confirmar, o sistema faz um **backup** ("…-antes-de-importar.zip") e grava tudo de uma vez.

## Mensagens do WhatsApp

- A Dani escreve os textos na tela **Mensagens**. O botão do WhatsApp (no pedido, na lista de pedidos, no orçamento em PDF, no Painel e no cadastro do cliente) abre a conversa com o texto cadastrado, já preenchido com os dados. O envio continua sendo feito por ela, no WhatsApp: o link `wa.me` só abre a conversa com o texto pronto (enviar sozinho exigiria a API paga do WhatsApp Business).
- **Cliente fiel 👑:** cliente com **3 pedidos confirmados ou mais** (sem contar orçamentos e cancelados) — ou marcada como fiel no cadastro — ganha o selo da coroa no cadastro, no pedido e no **orçamento em PDF** (ao lado do nome), e nas mensagens `{nome}` e `{nome_completo}` vão com a coroa ("Ana 👑"). O número de pedidos fica em `Cliente.PedidosParaSerFiel`.
- A mensagem do pedido muda conforme a etapa; pedido entregue com valor em aberto usa a mensagem de **cobrança**.
- **Abre sozinho a partir de Em produção:** quando o pedido passa para **Em produção**, **Pronto** ou **Entregue** (pelo botão de avançar ou pela edição), o sistema abre na hora a conversa da cliente com a mensagem da etapa — a Dani só confere e aperta **Enter**. Cada uma dessas etapas tem a chave **"Abrir o WhatsApp sozinho"** na tela Mensagens (ligada por padrão, coluna `AbrirAutomatico`). Pedido antigo (histórico) nunca abre.
- **Aniversário:** o Painel mostra quem faz aniversário hoje e nos próximos 7 dias, com o botão da mensagem.
- **Variáveis:** `{nome}`, `{nome_completo}`, `{atelier}`, `{pedido}`, `{produtos}`, `{total}`, `{falta_pagar}`, `{data_entrega}`, `{pix}` e as frases automáticas `{frase_pagamento}`, `{frase_falta_pagar}` e `{frase_entrega}`.
- Mensagem vazia ou igual ao padrão usa o texto padrão do sistema. Os textos ficam na tabela `MensagensWhatsApp` (entram no backup).

## Backup (OneDrive ou Google Drive)

O sistema **não se conecta direto à nuvem**. Ele salva o backup numa pasta do computador; se essa pasta estiver dentro do **OneDrive** ou do **Google Drive para computador**, o aplicativo deles envia o arquivo para a nuvem sozinho. Assim funciona com qualquer um dos dois (ou com um pendrive), e trocar de serviço é só mudar a pasta na tela **Backup**. Ligar o sistema às APIs do Google/Microsoft exigiria cadastro de aplicativo, login OAuth e guarda de tokens — desnecessário para um sistema que roda num computador só.

- **O que vai no backup:** um `.zip` (`backup-AAAA-MM-DD_HHMMSS.zip`) — ou, com senha cadastrada, um **`.dgbackup` cifrado** (veja *Segurança e proteção dos dados*) — com uma cópia do banco feita com `VACUUM INTO` (segura mesmo com o sistema aberto) e a pasta `Arquivos` (fotos dos pedidos).
- **Automático:** um por dia, 30 segundos depois de abrir o sistema ou, se ele ficar aberto, na virada do dia (verifica a cada 30 minutos, via `BackgroundService`). Se falhar, tenta de novo a cada 30 minutos.
- **Pasta:** escolhida na tela (o sistema sugere o OneDrive, o Google Drive e pendrives que encontrar). Sem escolha, usa `Documentos\DaniGestao-Backups`. A pasta e a data do último backup ficam em `backup.json`, fora do banco — restaurar um backup antigo não muda essa configuração.
- **Limpeza:** ficam os **30 mais recentes**; os mais antigos são apagados.
- **Restaurar:** de um backup da lista ou de um arquivo enviado (`.zip` ou `.dgbackup`, computador novo — o protegido pede a senha). O sistema confere se o arquivo é mesmo um backup, **guarda o estado atual antes** (`...-antes-de-restaurar.zip`), copia o banco com a API de backup do SQLite, troca as fotos e atualiza o banco se o backup for de uma versão anterior.
- **Aviso no Painel:** quando a última tentativa falhou (pasta não existe, pendrive desconectado...) ou quando passa de 3 dias sem backup.

## Segurança e proteção dos dados

- **Senha forte (login e backup):** pelo menos 8 caracteres, com **letra, número e caractere especial** (`Servicos/RegraSenha.cs`). A tela marca em verde cada regra cumprida enquanto ela digita; quem decide é o servidor, que diz exatamente o que falta (ex.: "A senha precisa ter um número e ter um caractere especial").
- **Backup com senha:** na tela **Backup → Senha do backup**, a Dani cadastra uma senha e os backups passam a ser arquivos **`.dgbackup` cifrados com AES-256-GCM** (`Servicos/CriptografiaBackup.cs`). A senha vira a chave por **PBKDF2** (SHA-256, 200 mil repetições, sal aleatório); o GCM também detecta arquivo alterado ou senha errada. Sem a senha, o arquivo não abre nem como .zip.
- **Backup automático continua sozinho:** a senha fica no `backup.json` **cifrada pelo Windows (DPAPI)** — só o usuário do Windows deste computador consegue lê-la. Em **outro computador**, a restauração pede a senha digitada. **Sem a senha, não há como abrir o backup**: por isso a tela pede para anotá-la.
- **Sem senha inicial escrita em arquivo:** num sistema novo (sem nenhum usuário), o login manda para o **Primeiro acesso**, onde a Dani cria o usuário e uma senha forte. A tela só funciona enquanto não existe nenhum usuário.
- **Troca obrigatória:** quando `Usuario.TrocarSenha` está ligado, o login recebe a marca `TrocarSenha` e o `BaseController.OnActionExecuting` manda toda tela para **Alterar senha**. Compatibilidade: se um `appsettings.json` antigo ainda tiver `AdminInicial:Senha` e a usuária ainda usar essa senha, o sistema liga a troca obrigatória ao abrir (`DbInicializador.MarcarSenhaInicialAntiga`).
- **Limite de tentativas:** 5 senhas erradas seguidas bloqueiam o login por 5 minutos (`Servicos/TentativasLogin.cs`).
- **Login mais curto:** sem "Manter conectada", o login acaba ao fechar o programa; marcado, vale até **8 horas sem uso**. Cookie `HttpOnly` e `SameSite=Strict`.
- **Já existia:** sistema só acessível pelo próprio computador (`127.0.0.1`), login obrigatório em todas as telas, senha com hash PBKDF2, proteção CSRF em todos os formulários, consultas parametrizadas (EF Core) e proteção contra "zip slip" na restauração.
- **LGPD (boas práticas):** guardar só os dados necessários das clientes, excluir o cadastro quando a cliente pedir, proteger os backups com senha e ativar a verificação em duas etapas na conta da nuvem (OneDrive/Google).

## Configurações (regras editáveis)

Tela **Configurações** (menu lateral). Tabela `ConfiguracoesSistema` com **uma linha só**; sem linha salva, valem os valores de antes (que eram fixos no código).

| Configuração | Padrão | Limite | Onde é usada |
|---|---|---|---|
| Pedidos para virar cliente fiel 👑 | 3 | 1–50 | `Cliente.Fiel` (orçamento, WhatsApp, clientes, pedido) |
| Validade do orçamento | 7 dias (ou o `Atelier:ValidadeOrcamentoDias` do appsettings) | 1–90 | Orçamento em PDF |
| Prazo de entrega sugerido | 7 dias | 1–180 | Pedido novo |
| Próximas entregas na Agenda | 7 dias | 1–60 | Agenda |
| Aniversários no Painel | 7 dias | 0–60 | Painel |
| Aviso de backup atrasado | 3 dias | 1–30 | Painel / Backup |
| Backups guardados | 30 | 5–365 | Backup (apaga os mais antigos) |

- **`ConfiguracoesServico`** (singleton, com **cache**): lê o banco ao abrir o programa (e depois de restaurar um backup) e troca o cache ao salvar, então vale no próximo clique, sem reiniciar. As telas recebem o serviço por injeção de dependência (`configuracoes.Atual`); o Model `Cliente` e o `BackupServico` recebem os valores em propriedades `static`.
- **Limites** (`[Range]` no Model) impedem valores que quebrariam o sistema. Cada mudança entra no **Registro de alterações** ("Validade do orçamento (dias): 7 → 15").
- **Dados do atelier** (nome, WhatsApp, Instagram, e-mail, cidade, chave Pix): usados no orçamento em PDF e nas variáveis `{atelier}` e `{pix}` das mensagens. Na primeira vez que esta versão abre, se o banco ainda não tiver dados do atelier e o `appsettings.json` antigo tiver a seção `Atelier`, os dados são copiados para o banco (uma vez só; depois o arquivo não é mais lido). "Voltar as regras ao padrão" não mexe nesses dados.
- **Conta de acesso:** nome que aparece no sistema e usuário do login (único); a senha muda em **Alterar senha**.
- **Segurança fica de fora de propósito:** senha forte e bloqueio após 5 tentativas não são editáveis, para ninguém conseguir enfraquecê-los pelo sistema.
- **Banco:** tabela nova → migration `ConfiguracoesSistema` (`Add-Migration ConfiguracoesSistema`).
- **Dados do atelier e troca obrigatória de senha:** colunas novas → migration `DadosDoAtelier` (`Add-Migration DadosDoAtelier`).

## Registro de alterações (auditoria)

Tela **Registro de alterações** (menu lateral, perto do Backup) e bloco **Histórico de alterações** em cada pedido.

- **Automático:** o `PapelariaContext` sobrescreve o `SaveChanges`. Antes de salvar, a classe `Data/RegistroDeAlteracoes.cs` lê o **ChangeTracker** do EF Core (que guarda o valor antigo de cada campo) e monta as frases; depois de salvar, grava as linhas na tabela `RegistrosAlteracao`, na **mesma transação**. Nenhuma tela precisa lembrar de registrar.
- **Quem:** o usuário logado (vem do cookie de login pelo `IHttpContextAccessor`); `sistema` quando foi o próprio programa.
- **O quê:** "Prazo de entrega: 10/12/2026 → 12/12/2026 · Status: Pronto → Entregue", com os nomes dos campos iguais aos da tela (`[Display]` dos Models). Itens, materiais do pedido e ficha do produto aparecem como lista "antes → depois" dentro do registro do pai. Pedido novo = uma linha só (sem uma linha por item/pagamento).
- **Fica de fora:** a senha (aparece só "Senha alterada"), o histórico do estoque (que já é um histórico, com motivo e pedido), a quantidade do material (está no histórico do estoque) e controles internos.
- **Importação da planilha:** grava **uma** linha de resumo (`db.SemRegistro()` desliga o registro linha a linha). **Login:** entradas e senhas erradas (a senha digitada nunca é gravada).
- **Pedido excluído:** o número pode voltar a ser usado, então o histórico antigo é desligado dele (continua na tela geral, com "Pedido nº ...").
- **Não dá para editar nem apagar** uma linha pela tela: é isso que faz o registro valer como prova do que aconteceu.
- **Banco:** tabela nova → migration `RegistroAlteracoes` (`Add-Migration RegistroAlteracoes`).

## Programa para Windows (janela própria)

O sistema abre como um **programa**: uma janela "Dani Gestão", com ícone na barra de tarefas, sem navegador e sem barra de endereço.

- A janela usa o **WebView2** (motor do Microsoft Edge, já instalado no Windows 10 e 11) para mostrar as telas. O servidor do sistema roda **dentro do próprio programa**, numa porta livre de `127.0.0.1` (só o próprio computador acessa). Fechar a janela desliga o sistema.
- Só abre **uma cópia** por vez (abrir de novo mostra um aviso).
- Links de fora (WhatsApp, Instagram, e-mail) abrem no navegador/aplicativo do computador. Links do sistema que abrem em outra aba (orçamento em PDF, fotos da arte) abrem numa janela extra do programa, com o mesmo login.
- Imprimir (Ctrl+P), procurar (Ctrl+F), zoom (Ctrl + roda do mouse), baixar arquivos e escolher fotos funcionam como no Edge.
- Os dados do WebView2 (login lembrado) ficam em `%LocalAppData%\DaniGestao`. O banco, as fotos e o `backup.json` ficam na pasta do programa.
- Sem o WebView2 (raro), o sistema abre no navegador e a janela fica aberta só para mantê-lo ligado.
- Código: `Desktop/JanelaPrincipal.cs` (janelas) e o final do `Program.cs` (liga o sistema, abre a janela e desliga ao fechar).

### Publicar e instalar no computador da Dani

1. No Visual Studio: botão direito no projeto → **Publicar** → **Pasta** → em configurações: **Release**, **win-x64**, **Autossuficiente**. Pelo terminal:
   ```
   dotnet publish DaniGestao -c Release -r win-x64 --self-contained true -o C:\Publicar\DaniGestao
   ```
2. Copie a pasta para o computador dela (ex.: `C:\DaniGestao`).
3. Clique com o botão direito em **`DaniGestao.exe`** → **Enviar para → Área de trabalho (criar atalho)**. Pronto: é só abrir pelo atalho.
4. Para atualizar: publique de novo e copie por cima, **sem apagar** o `dani-gestao.db`, a pasta `Arquivos` e o `backup.json` (são os dados dela).

## Como rodar (Visual Studio)

1. Abra **`DaniGestao.sln`**.
2. Aguarde o Visual Studio restaurar os pacotes NuGet (`Microsoft.EntityFrameworkCore.Sqlite` e `Microsoft.Web.WebView2`).
3. Aperte **F5**. Há dois perfis de execução (lista ao lado do botão ▶):
   - **Programa (janela)** — padrão: abre a janela do programa.
   - **Navegador** — abre no navegador em `https://localhost:7180`, como antes (útil para usar as ferramentas do navegador).

**Primeiro acesso:** num banco novo, a tela de login abre o **Primeiro acesso**: informe seu nome, um usuário e uma senha forte (8+ caracteres com letra, número e caractere especial). Depois, preencha os **dados do atelier** em **Configurações**.

> Pelo terminal: `cd DaniGestao` e depois `dotnet run` (janela) ou `dotnet run -- --navegador` (navegador).

## Banco de dados

- **SQLite**: o arquivo `dani-gestao.db` é criado sozinho na pasta `DaniGestao` na primeira execução.
- Rodando pelo Visual Studio (modo *Development*), o sistema carrega **dados fictícios** de clientes, pedidos e materiais, úteis para os prints do relatório. Para começar vazio, mude `CarregarDadosDeExemplo` para `false` em `appsettings.Development.json` e apague o `dani-gestao.db`.
- **Migrations do EF Core:** o banco é criado e atualizado pelas migrations da pasta `Migrations` (o histórico das mudanças do banco em C#). Ao abrir, `AtualizacaoBanco.Preparar` chama `Database.Migrate()`, que aplica só as migrations que faltam e anota cada uma na tabela `__EFMigrationsHistory`, **sem apagar os dados**.
- **Bancos de antes das Migrations** (o da Dani até esta versão, ou um backup antigo restaurado) não têm esse histórico: o sistema completa as colunas pelo jeito antigo (`DbInicializador.AtualizarEsquema`) e anota a migration `Inicial` como já aplicada (*baseline*). Daí em diante, só migrations novas são aplicadas. Materiais antigos em metro viram centímetro (quantidades × 100, valor por unidade ÷ 100) e os de peso viram unidade.
- **Mudou um Model? (para quem programa)**
  1. Altere a classe (ex.: nova propriedade em `Cliente`).
  2. No Visual Studio: **Ferramentas → Gerenciador de Pacotes do NuGet → Console do Gerenciador de Pacotes**, projeto padrão `DaniGestao`, e rode `Add-Migration NomeDaMudanca` (ex.: `Add-Migration ClienteInstagram`).
  3. Confira o arquivo gerado em `Migrations/` (métodos `Up` = aplicar e `Down` = desfazer) e rode o sistema: a migration é aplicada sozinha, aqui e no computador da Dani na próxima atualização.
  - Errou antes de rodar? `Remove-Migration` apaga a última. **Não use `Update-Database`**: quem aplica é o próprio sistema ao abrir.
  - Os comandos usam `Data/FabricaContextoDesign.cs`, que cria o `PapelariaContext` sem abrir o sistema inteiro.
- Na primeira execução, a precificação já vem com os valores da planilha da Dani (salário R$ 2.000, 22 dias × 8 h, lucro 30%, cartão 15% e os 16 custos fixos, total R$ 3.654,79) e os **163 insumos** da planilha (`Data/InsumosPlanilha.cs`), sem controle de estoque. Isso acontece uma vez só: insumos excluídos depois não voltam.

## Modelagem de dados

```
Cliente  (Id, Nome, Telefone, Cpf, Email, Cep, Endereco, Cidade, Aniversario, Recorrente ("Cliente fiel" na tela), Observacoes, CadastradoEm)
   │ 1
   │
   │ N
Pedido   (Id, ClienteId, DataPedido, DataEntrega, FormaEntrega, EnderecoEntrega, ValorFrete,
          CondicaoPagamento, Status, Observacoes, EstoqueBaixado, TempoRealMinutos, TaxaUrgencia, Historico)
   │ 1                              │ 1
   │ N                              │ N
ItemPedido (Id, PedidoId, Produto,  Pagamento (Id, PedidoId, Data, Valor,
            ProdutoId,               Forma, Observacao)
            TempoPrevistoMinutos,
            Quantidade,
            Personalizacao,
            PrecoUnitario)

ItemAdicional (Id, ItemPedidoId, Descricao, Valor)      → adicionais de cada item (ItemPedido 1 ── N)
ArquivoPedido (Id, PedidoId, NomeArquivo, NomeOriginal, ContentType, Tamanho, Tipo, Descricao, EnviadoEm)
                                                        → fotos da arte (Pedido 1 ── N)
Produto (Id, Nome, Categoria, PrecoPadrao, Descricao, Ativo, TempoProducaoMinutos, PecasPorLote, PercentualLucro)   → catálogo
ProdutoMaterial (Id, ProdutoId, MaterialId, Quantidade) → ficha de custo (Produto N ── N Material)
ConfiguracaoPrecificacao (Id, SalarioDesejado, DiasPorMes, HorasPorDia, PercentualLucroPadrao, PercentualCartao, ValorTaxaUrgencia, InsumosIniciaisCarregados)
CustoFixo (Id, Descricao, Valor, Observacao)            → custos fixos mensais
MensagemWhatsApp (Id, Chave, Texto)                     → mensagens prontas (tabela "MensagensWhatsApp")
AdicionalCatalogo (Id, Nome, Valor, Ativo)                     → catálogo de adicionais (tabela "Adicionais")

Material (Id, Nome, Categoria, TipoMedida, ControlaEstoque, QuantidadeAtual, QuantidadeMinima, ValorUnitario, ValorFrete, FretePorUnidade, Observacoes, AtualizadoEm)
PedidoMaterial (Id, PedidoId, MaterialId, Quantidade, Extra) → materiais usados em cada pedido (da ficha ou extra)
MovimentacaoEstoque (Id, MaterialId, Data, Tipo, Quantidade, SaldoDepois, ValorUnitario, PedidoId, Observacao)
                                                        → histórico de entradas e saídas (Material 1 ── N)
Usuario  (Id, Nome, Login, SenhaHash)
```

Valores **calculados** (não ficam no banco): preço de cada unidade = preço base + adicionais (fica gravado em `PrecoUnitario`); total do pedido = soma de quantidade × preço dos itens + frete + taxa de urgência; custo do material = valor unitário + frete da compra ÷ quantidade; valor pago = soma dos pagamentos; falta = total − pago; entrada necessária = depende da condição (100%, 50% ou 0%).

**Status do pedido:** Orçamento → Elaboração de arte → Em produção → Pronto → Entregue (ou Cancelado).

## Arquitetura: telas (controllers) e regras (serviços)

O sistema segue o padrão **MVC** com uma camada de **serviços** para as regras de negócio:

```
Navegador/janela ──► Controller (tela) ──► Serviço (regra de negócio) ──► PapelariaContext (EF Core) ──► SQLite
                         │                        │
                     View (Razor)          sem TempData/ModelState/View:
                  mensagens e redirecionamentos   só regras e banco → testável
```

- **Controller** recebe o formulário, chama o serviço e decide **qual mensagem mostrar** (verde, vermelha, amarela) e **para onde ir**. Ex.: `PedidosController.AvancarStatus` chama `PedidoServico.AvancarEtapaAsync` e, conforme o resultado, mostra "Pedido #12 agora está: Em produção" ou o motivo de não ter avançado.
- **`PedidoServico`**: montar o pedido do formulário (preço com adicionais, tempo e materiais da ficha, entrega, "pagar depois"), regras de pagamento por etapa, salvar, editar (acertando o estoque), avançar etapa e excluir (devolvendo o material e liberando o número).
- **`EstoqueServico`**: conferir faltas, dar baixa, devolver, aviso de estoque baixo e desvincular o número de um pedido excluído do histórico.
- **Injeção de dependência:** os serviços são registrados no `Program.cs` com `AddScoped` (um por requisição) e chegam prontos no construtor do controller. Como usam o **mesmo `PapelariaContext`** da requisição, tudo é gravado junto no mesmo `SaveChanges`.
- **Por que separar:** o `PedidosController` caiu de ~45 mil para ~32 mil caracteres, cada regra fica num lugar só (reaproveitável por outras telas) e os testes (`PedidoServicoTests`, `EstoqueTests`) conferem as regras **sem tela, TempData ou HttpContext**.

## Estrutura

```
DaniGestao/
├── Program.cs              → configuração (banco, login, cultura pt-BR, rotas)
├── appsettings.json        → conexão do banco (dados do atelier e usuário ficam no banco)
├── Models/                 → Cliente, Pedido, ItemPedido, Pagamento, Material, PedidoMaterial,
│                             MovimentacaoEstoque, Produto, AdicionalCatalogo, ItemAdicional,
│                             ArquivoPedido, Usuario, ProdutoMaterial, ConfiguracaoPrecificacao,
│                             CustoFixo, cálculo do preço (Precificacao.cs), enums e validações
├── Data/                   → PapelariaContext (EF Core), AtualizacaoBanco (Migrations), FabricaContextoDesign
│                             (comandos de migration) e DbInicializador (dados iniciais)
├── Migrations/             → histórico das mudanças do banco (gerado pelo Add-Migration)
├── Servicos/               → SenhaHelper (hash da senha), WhatsApp (links com mensagem pronta),
│                             PedidoServico e EstoqueServico (regras de negócio dos pedidos e do estoque),
│                             HistoricoEstoque (registro das movimentações), PrecificacaoDados, LeitorExcel e ImportacaoPlanilha (importar a planilha), Aniversarios (datas de aniversário), MensagensWhatsApp (textos e variáveis) e BackupServico
│                             (backup/restauração + BackupAutomatico, o backup diário)
├── Controllers/            → Conta, Painel, Agenda, Pedidos, Clientes, Catalogo, Estoque, Precificacao, Mensagens, Relatorios, Importacao, Backup
├── Desktop/                → janela do programa (WinForms + WebView2) e ícone dani.ico
├── Views/                  → telas (Razor + Bootstrap 5)
├── Arquivos/               → fotos dos pedidos (criada sozinha, fora do GitHub)
└── wwwroot/                → css/site.css, css/orcamento.css, js/site.js, js/pedido-form.js

DaniGestao.Tests/           → testes automáticos (xUnit): PrecificacaoTests, PedidoTests, EstoqueTests,
                              RelatorioTests, ImportacaoTests, WhatsAppTests, DocumentosTests, SegurancaTests, PedidoServicoTests, MigracoesTests e a pasta Apoio
                              (banco de teste na memória, dados de exemplo, planilha .xlsx de teste)
```

## Testes automáticos

O projeto **DaniGestao.Tests** (xUnit), na mesma solução, confere sozinho as regras mais importantes do sistema, para que uma mudança futura não quebre um cálculo sem ninguém perceber.

- **Rodar:** no Visual Studio, menu **Teste → Gerenciador de Testes → Executar todos** (ou `dotnet test` na pasta `C:\Projetos\DaniGestao`). Verde = tudo certo; vermelho mostra qual regra quebrou e por quê.
- **Banco de teste:** cada teste cria um **SQLite só na memória** (`Apoio/BancoDeTeste.cs`), com as mesmas tabelas do sistema. Ele some no fim do teste: o `dani-gestao.db` nunca é tocado.
- **O que é testado:**

| Arquivo | O que confere |
|---|---|
| `PrecificacaoTests` | Valor por minuto, custo, margem, preço no Pix e com tarifa (ex.: 60 min + R$ 48,50 → R$ 135,51), lote (R$ 135,51 ÷ 5 = R$ 27,10), limites |
| `PedidoTests` | Total (itens + frete + urgência), falta pagar, entrada (antecipado / 50% / depois), quando mexe no estoque, cliente fiel 👑 |
| `EstoqueTests` | Custo com frete, material em falta, histórico; baixa ao entrar "Em produção" (pela tela), bloqueio sem material, orçamento sem pagamento, pedido antigo sem baixa, exclusão devolvendo o material e liberando o número (pelo `PedidoServico`) |
| `PedidoServicoTests` | Preço com adicionais, materiais da ficha × quantidade ÷ lote, retirada sem frete, endereço do cadastro, "pagar depois" só para fiel, erros de prazo e de pedido vazio, regra de pagamento por etapa e edição acertando o estoque |
| `MigracoesTests` | A migration `Inicial` existe, banco novo criado pelas migrations, banco de antes das migrations adotado sem perder dados e abrir de novo não muda nada |
| `DocumentosTests` | CPF ou CNPJ: descobre o tipo, valida (inclusive o CNPJ alfanumérico, com o exemplo oficial da Receita) e formata |
| `SegurancaTests` | Backup cifrado (abre com a senha certa, recusa senha errada e arquivo alterado), hash da senha, bloqueio após 5 tentativas e regra de senha forte (letra, número e caractere especial) |
| `RelatorioTests` | Vendido (só confirmados do mês), recebido, custo do mês (baixas + custo da planilha) e a sobra estimada |
| `ImportacaoTests` | Planilha .xlsx montada no teste: prévia sem gravar, clientes, pedidos antigos pagos com o nº da planilha, sem duplicar ao importar de novo, avisos e erros; **sincronização**: cliente e pedido atualizados pela planilha editada (sem perder o que foi escrito no sistema), endereço completo mantido e pedido feito no sistema intocado |
| `FiltroPedidosTests` | Ordem pelo nº e pelo nome (ignorando acento e maiúscula), prazo de um dia ou período (datas invertidas arrumadas), retirada/entrega, entregue/não entregue, pago/sem valor/não pago e a aba que combina com os filtros |
| `RegistroAlteracoesTests` | Quem/quando/o quê ao criar, "antes → depois" dos campos e dos itens, pedido novo numa linha só, salvar sem mudar nada não registra, pagamento no histórico do pedido, exclusão soltando o número, senha nunca gravada e o modo sem registro da importação |
| `ConfiguracoesTests` | Valores padrão (os de antes), validade do appsettings respeitada, dados do atelier vindos do appsettings antigo uma vez só (e nunca mais), sistema novo com nome genérico, "voltar ao padrão" sem apagar o atelier, nome e Pix nas mensagens, senha inicial antiga ligando a troca obrigatória, salvar valendo na hora e guardado no banco, uma linha só, cópia que não muda o sistema, mudança no Registro de alterações, limites recusados e a coroa seguindo a quantidade configurada |
| `WhatsAppTests` | Link com 55 e emojis (👑), telefone inválido, formatação de telefone, coroa na mensagem, abrir sozinho a partir de "Em produção" |

- **Padrão dos testes (AAA):** cada teste **monta** os dados (Arrange), **executa** a regra (Act) e **confere** o resultado com `Assert` (Assert). Os nomes dos testes dizem a regra em português, então a lista do Gerenciador de Testes funciona como uma "documentação viva" das regras do atelier.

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
