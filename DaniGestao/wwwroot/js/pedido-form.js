// =========================================================
// Formulário de pedido: itens dinâmicos, total, entrega e regra de pagamento
// =========================================================
(() => {
  const form = document.getElementById("formPedido");
  if (!form) return;

  const corpo = document.getElementById("itens");
  const modelo = document.getElementById("modeloItem");
  const totalEl = document.getElementById("totalPedido");
  const campoCliente = document.getElementById("campoCliente");
  const campoCondicao = document.getElementById("campoCondicao");
  const regraBox = document.getElementById("regraPagamento");
  const blocoEndereco = document.getElementById("blocoEndereco");
  const dicaEndereco = document.getElementById("dicaEndereco");
  const campoPagamento = document.getElementById("pagamentoValor");
  const campoStatus = document.getElementById("campoStatus");
  const campoFrete = document.getElementById("campoFrete");
  const campoUrgencia = document.getElementById("campoUrgencia");
  const detalheTotal = document.getElementById("detalheTotal");
  const avisoStatus = document.getElementById("avisoStatus");
  const campoHistorico = document.getElementById("campoHistorico"); // pedido antigo: não mexe no estoque
  const ehHistorico = () => campoHistorico?.checked === true;
  const jaPago = parseFloat(form.dataset.jaPago || "0") || 0; // pagamentos já registrados (edição)
  const percentualCartao = parseFloat(form.dataset.cartao || "0") || 0; // diferença cartão × Pix
  const clientes = window.clientesInfo || {};
  const fichas = window.fichasCatalogo || {};     // { idProduto: { tempo, materiais: [{ id, qtd }] } }
  const infoMateriais = window.materiaisInfo || {}; // { idMaterial: { nome, sigla, estoque, controla } }
  const tempoPrevistoEl = document.getElementById("tempoPrevisto");
  const totalPixEl = document.getElementById("totalPix");

  const brl = (v) => v.toLocaleString("pt-BR", { style: "currency", currency: "BRL" });

  // "1.250,50" → 1250.5 | "92.50" → 92.5 | "92,5" → 92.5
  const numero = (texto) => {
    let v = (texto || "").replace(/\s|R\$/g, "");
    if (v.includes(",")) v = v.replace(/\./g, "").replace(",", ".");
    const n = parseFloat(v);
    return isNaN(n) ? 0 : n;
  };

  // ---------- Itens (cartões com produto, preço base e adicionais) ----------
  const linhas = () => [...corpo.querySelectorAll(".item-card")];
  const dinheiroTexto = (v) => v.toFixed(2).replace(".", ",");

  // Produtos do catálogo (datalist #produtosCatalogo): nome → { id, preço aplicado }
  const catalogo = {};
  document.querySelectorAll("#produtosCatalogo option").forEach((op) => {
    catalogo[op.value.trim().toLowerCase()] = { id: op.dataset.id, preco: parseFloat(op.dataset.preco || "0") };
  });

  const tempoTexto = (min) => {
    const h = Math.floor(min / 60), m = min % 60;
    return h === 0 ? `${m} min` : m === 0 ? `${h} h` : `${h} h ${m} min`;
  };
  const qtdTexto = (v) => v.toLocaleString("pt-BR", { maximumFractionDigits: 3 });

  // Lista os adicionais marcados/escritos de um item: [{ descricao, valor }]
  const adicionaisDoItem = (card) => {
    const lista = [];
    card.querySelectorAll("[data-adicional]:checked").forEach((chk) => {
      lista.push({ descricao: chk.dataset.descricao, valor: parseFloat(chk.dataset.valor || "0") });
    });
    card.querySelectorAll(".avulso-linha").forEach((linha) => {
      const descricao = linha.querySelector("[data-avulso-desc]").value.trim();
      const valor = numero(linha.querySelector("[data-avulso-valor]").value);
      if (descricao) lista.push({ descricao, valor });
    });
    return lista;
  };

  // Dá nome aos campos: Itens[0].Produto, Itens[0].Adicionais[0].Descricao... (o ASP.NET monta a lista assim)
  const reindexar = () => {
    linhas().forEach((card, i) => {
      card.querySelectorAll("[data-campo]").forEach((campo) => {
        campo.name = `Itens[${i}].${campo.dataset.campo}`;
      });
      const escondidos = card.querySelector("[data-hidden-adicionais]");
      escondidos.innerHTML = "";
      adicionaisDoItem(card).forEach((ad, j) => {
        [["Descricao", ad.descricao], ["Valor", dinheiroTexto(ad.valor)]].forEach(([campo, valor]) => {
          const input = document.createElement("input");
          input.type = "hidden";
          input.name = `Itens[${i}].Adicionais[${j}].${campo}`;
          input.value = valor;
          escondidos.appendChild(input);
        });
      });
    });
  };

  let total = 0;
  const recalcular = () => {
    total = 0;
    linhas().forEach((card) => {
      const qtd = parseInt(card.querySelector('[data-campo="Quantidade"]').value, 10) || 0;
      const base = numero(card.querySelector('[data-campo="PrecoBase"]').value);
      const extras = adicionaisDoItem(card).reduce((soma, ad) => soma + ad.valor, 0);
      const unitario = base + extras;
      const subtotal = qtd * unitario;
      total += subtotal;
      card.querySelector("[data-subtotal]").textContent = brl(subtotal);
      card.querySelector("[data-preco-unit]").textContent = extras > 0
        ? `${brl(base)} + ${brl(extras)} = ${brl(unitario)}/un`
        : `${brl(unitario)}/un`;
    });

    // Frete só conta quando é entrega
    const ehEntrega = form.querySelector("[data-entrega]:checked")?.value === "Entrega";
    const frete = ehEntrega && campoFrete ? numero(campoFrete.value) : 0;
    // Taxa de urgência (caixa marcada no passo 5)
    const urgencia = campoUrgencia?.checked ? parseFloat(campoUrgencia.dataset.taxa || "0") || 0 : 0;
    const partes = [];
    if (frete > 0) partes.push(`frete ${brl(frete)}`);
    if (urgencia > 0) partes.push(`urgência ${brl(urgencia)}`);
    if (detalheTotal) detalheTotal.textContent = partes.length ? `itens ${brl(total)} + ${partes.join(" + ")}` : "";

    // No Pix: os itens sem a diferença do cartão (ex.: −15%); frete e urgência não mudam
    if (totalPixEl) totalPixEl.textContent = percentualCartao > 0 && total > 0
      ? `No Pix: ${brl(total * (1 - percentualCartao / 100) + frete + urgencia)}`
      : "";

    total += frete + urgencia;
    totalEl.textContent = brl(total);
    atualizarRegra();
    atualizarFicha();
  };

  // ---------- Ficha dos produtos: tempo previsto e materiais automáticos ----------
  const corpoAuto = document.getElementById("materiaisAuto");
  const semAuto = document.getElementById("semMateriaisAuto");
  let necessarioPorMaterial = {}; // ficha + extras, para conferir o estoque

  const materiaisDaFicha = () => {
    const mapa = {};
    let minutos = 0;
    linhas().forEach((card) => {
      const ficha = fichas[card.querySelector('[data-campo="ProdutoId"]').value];
      const qtd = parseInt(card.querySelector('[data-campo="Quantidade"]').value, 10) || 0;
      if (!ficha || qtd <= 0) return;
      // Ficha de lote (ex.: 5 sacolinhas): tempo e materiais da ficha ÷ peças do lote, × quantidade pedida
      const pecas = Math.max(1, ficha.pecas || 1);
      minutos += ((ficha.tempo || 0) * qtd) / pecas;
      ficha.materiais.forEach((m) => (mapa[m.id] = (mapa[m.id] || 0) + (m.qtd * qtd) / pecas));
    });
    return { mapa, minutos };
  };

  const textoEstoque = (idMaterial, precisa) => {
    const info = infoMateriais[idMaterial];
    if (!info) return { texto: "—", falta: false };
    if (!info.controla) return { texto: "sem controle de estoque", falta: false };
    if (ehHistorico()) return { texto: "pedido antigo: não mexe no estoque", falta: false };
    const texto = `${qtdTexto(info.estoque)} ${info.sigla}`;
    const falta = precisa > info.estoque + 0.0001;
    return { texto: falta ? `${texto} — insuficiente` : texto, falta };
  };

  function atualizarFicha() {
    const { mapa, minutos } = materiaisDaFicha();
    if (tempoPrevistoEl) tempoPrevistoEl.innerHTML = minutos > 0
      ? `<i class="bi bi-hourglass-split"></i> Tempo previsto: <strong>${tempoTexto(Math.round(minutos))}</strong>`
      : "";

    // Total necessário por material (ficha + extras)
    necessarioPorMaterial = { ...mapa };
    linhasMat().forEach((tr) => {
      const id = tr.querySelector('[data-campo-mat="MaterialId"]').value;
      if (id === "0") return;
      necessarioPorMaterial[id] = (necessarioPorMaterial[id] || 0) + numero(tr.querySelector('[data-campo-mat="Quantidade"]').value);
    });

    if (corpoAuto) {
      const ids = Object.keys(mapa).sort((a, b) => (infoMateriais[a]?.nome || "").localeCompare(infoMateriais[b]?.nome || "", "pt-BR"));
      corpoAuto.innerHTML = "";
      ids.forEach((id) => {
        const info = infoMateriais[id] || { nome: "(material excluído)", sigla: "" };
        const estoque = textoEstoque(id, necessarioPorMaterial[id]);
        const tr = document.createElement("tr");
        tr.innerHTML = `<td></td><td class="text-end text-nowrap"></td><td><span class="mat-disponivel"></span></td>`;
        tr.children[0].textContent = info.nome;
        tr.children[1].textContent = `${qtdTexto(Math.round(mapa[id] * 1000) / 1000)} ${info.sigla}`;
        const disp = tr.querySelector(".mat-disponivel");
        disp.textContent = estoque.texto;
        disp.classList.toggle("falta", estoque.falta);
        corpoAuto.appendChild(tr);
      });
      semAuto?.classList.toggle("d-none", ids.length > 0);
    }
    linhasMat().forEach(atualizarLinhaMaterial);
  }

  // Produto do catálogo escolhido → guarda o vínculo (ficha) e preenche o preço aplicado
  // (o preço só é trocado se estava vazio ou era o preço automático do produto anterior)
  const aplicarProdutoCatalogo = (campoProduto) => {
    const card = campoProduto.closest(".item-card");
    const campoPreco = card.querySelector('[data-campo="PrecoBase"]');
    const campoId = card.querySelector('[data-campo="ProdutoId"]');
    const produto = catalogo[campoProduto.value.trim().toLowerCase()];
    const idAntes = campoId.value;
    campoId.value = produto ? produto.id : "";
    if (campoId.value !== idAntes) atualizarFicha();
    if (!produto) return;
    const preco = produto.preco;
    const atual = numero(campoPreco.value);
    const anteriorAutomatico = parseFloat(campoPreco.dataset.precoAuto || "NaN");
    if (atual === 0 || atual === anteriorAutomatico) {
      campoPreco.value = dinheiroTexto(preco);
      campoPreco.dataset.precoAuto = String(preco);
      recalcular();
    }
  };

  const novoAvulso = () => {
    const div = document.createElement("div");
    div.className = "avulso-linha";
    div.innerHTML = `
      <input class="form-control form-control-sm" placeholder="Ex.: fita de cetim extra" data-avulso-desc>
      <input class="form-control form-control-sm text-end" inputmode="decimal" placeholder="0,00" data-avulso-valor data-calc>
      <button type="button" class="btn btn-icon-round btn-sm" data-remover-avulso title="Remover adicional"><i class="bi bi-x"></i></button>`;
    return div;
  };

  document.getElementById("btnAddItem").addEventListener("click", () => {
    corpo.appendChild(modelo.content.cloneNode(true));
    reindexar();
    recalcular();
    linhas().at(-1).querySelector('[data-campo="Produto"]').focus();
  });

  corpo.addEventListener("click", (e) => {
    const remover = e.target.closest("[data-remover]");
    if (remover) {
      const card = remover.closest(".item-card");
      if (linhas().length > 1) {
        card.remove();
      } else {
        // Último item: só limpa
        card.querySelectorAll("[data-campo]").forEach((c) => (c.value = c.dataset.campo === "Quantidade" ? "1" : ""));
        card.querySelectorAll("[data-adicional]").forEach((c) => (c.checked = false));
        card.querySelector("[data-avulsos]").innerHTML = "";
      }
      reindexar();
      recalcular();
      return;
    }

    const addAvulso = e.target.closest("[data-add-avulso]");
    if (addAvulso) {
      const lista = addAvulso.closest(".item-card").querySelector("[data-avulsos]");
      const linha = novoAvulso();
      lista.appendChild(linha);
      linha.querySelector("[data-avulso-desc]").focus();
      return;
    }

    const removerAvulso = e.target.closest("[data-remover-avulso]");
    if (removerAvulso) {
      removerAvulso.closest(".avulso-linha").remove();
      recalcular();
    }
  });

  corpo.addEventListener("input", (e) => {
    if (e.target.matches("[data-calc]")) recalcular();
    if (e.target.matches('[data-campo="Produto"]')) aplicarProdutoCatalogo(e.target);
  });
  corpo.addEventListener("change", (e) => {
    if (e.target.matches("[data-adicional]")) recalcular();
    if (e.target.matches('[data-campo="Produto"]')) aplicarProdutoCatalogo(e.target);
  });

  // Na hora de salvar: dá nome a todos os campos dos itens e adicionais
  form.addEventListener("submit", () => {
    reindexar();
    reindexarMateriais();
  });

  // ---------- Entrega ou retirada ----------
  const atualizarEntrega = () => {
    const entrega = form.querySelector("[data-entrega]:checked")?.value === "Entrega";
    blocoEndereco.classList.toggle("d-none", !entrega);

    const info = clientes[campoCliente.value];
    if (!info) {
      dicaEndereco.textContent = "Escolha o cliente para usar o endereço do cadastro.";
    } else if (info.endereco) {
      dicaEndereco.textContent = `Se ficar em branco, usa o endereço do cadastro: ${info.endereco}`;
    } else {
      dicaEndereco.textContent = "Este cliente não tem endereço no cadastro. Preencha o endereço de entrega.";
    }
  };
  form.querySelectorAll("[data-entrega]").forEach((r) => r.addEventListener("change", () => {
    atualizarEntrega();
    recalcular();
  }));
  campoFrete?.addEventListener("input", () => recalcular());
  campoUrgencia?.addEventListener("change", () => recalcular());

  // ---------- Regra de pagamento ----------
  // Valores do select: 0 = Antecipado, 1 = 50% + 50%, 2 = Pagar depois
  function atualizarRegra() {
    atualizarAvisoStatus();
    const condicao = campoCondicao.value;
    const info = clientes[campoCliente.value];
    regraBox.classList.remove("alerta");

    if (condicao === "0") {
      regraBox.innerHTML = `Receber <strong>${brl(total)}</strong> antes de iniciar a produção.`;
    } else if (condicao === "1") {
      const entrada = Math.round((total / 2) * 100) / 100;
      regraBox.innerHTML = `Entrada de <strong>${brl(entrada)}</strong> para começar e <strong>${brl(total - entrada)}</strong> na entrega.`;
    } else if (info && !info.recorrente) {
      regraBox.classList.add("alerta");
      regraBox.innerHTML = `<strong>Atenção:</strong> esta cliente não está marcada como fiel. "Pagar depois" é só para clientes fiéis (marque no cadastro da cliente).`;
    } else {
      regraBox.innerHTML = `Cliente fiel: paga <strong>${brl(total)}</strong> depois da entrega.`;
    }
  }
  campoCondicao.addEventListener("change", atualizarRegra);

  // ---------- Aviso: status "Em produção" sem pagamento (cliente não marcada como fiel) ----------
  // Valores do status: 0 = Orçamento, 1 = Elaboração de arte, 2 = Em produção, 3 = Pronto, 4 = Entregue, 5 = Cancelado
  function atualizarAvisoStatus() {
    if (!campoStatus || !avisoStatus) return;
    const status = campoStatus.value;
    const info = clientes[campoCliente.value];
    const condicao = campoCondicao.value;
    const exigido = condicao === "0" ? total : condicao === "1" ? Math.round((total / 2) * 100) / 100 : 0;
    const pago = jaPago + (campoPagamento ? numero(campoPagamento.value) : 0);

    const bloqueia = !ehHistorico() && info && !info.recorrente && status !== "0" && status !== "5" && pago < exigido;
    avisoStatus.innerHTML = bloqueia
      ? `<i class="bi bi-lock-fill me-1"></i> Cliente não marcada como fiel: falta receber <strong>${brl(exigido - pago)}</strong> para salvar como "${campoStatus.options[campoStatus.selectedIndex].text}". Informe o valor recebido ou deixe como Orçamento.`
      : "";
  }
  campoStatus?.addEventListener("change", atualizarAvisoStatus);

  // Pedido antigo: normalmente já foi entregue, então troca "Orçamento" por "Entregue" ao marcar
  campoHistorico?.addEventListener("change", () => {
    if (ehHistorico() && campoStatus && campoStatus.value === "0") campoStatus.value = "4";
    atualizarAvisoStatus();
    atualizarFicha();
  });
  campoPagamento?.addEventListener("input", atualizarAvisoStatus);

  campoCliente.addEventListener("change", () => {
    atualizarEntrega();
    atualizarRegra();
  });

  // ---------- Botões "Recebeu 100%" / "Recebeu 50%" ----------
  form.querySelectorAll("[data-preencher]").forEach((botao) => {
    botao.addEventListener("click", () => {
      if (!campoPagamento) return;
      const valor = botao.dataset.preencher === "metade" ? Math.round((total / 2) * 100) / 100 : total;
      campoPagamento.value = valor.toFixed(2).replace(".", ",");
      atualizarAvisoStatus();
    });
  });

  // ---------- Materiais utilizados ----------
  const corpoMat = document.getElementById("materiais");
  const modeloMat = document.getElementById("modeloMaterial");
  const linhasMat = () => (corpoMat ? [...corpoMat.querySelectorAll("tr.mat-linha")] : []);

  // Renomeia para Materiais[0].MaterialId, Materiais[0].Quantidade...
  const reindexarMateriais = () => {
    linhasMat().forEach((tr, i) => {
      tr.querySelectorAll("[data-campo-mat]").forEach((campo) => {
        campo.name = `Materiais[${i}].${campo.dataset.campoMat}`;
      });
    });
  };

  // Mostra a unidade (un/cm/ml) e quanto tem no estoque; fica vermelho se o total (ficha + extra) passar do estoque
  function atualizarLinhaMaterial(tr) {
    const id = tr.querySelector('[data-campo-mat="MaterialId"]').value;
    const disp = tr.querySelector("[data-mat-disponivel]");
    tr.querySelector("[data-mat-sigla]").textContent = infoMateriais[id]?.sigla || "un";
    if (id === "0") {
      disp.textContent = "—";
      disp.classList.remove("falta");
      return;
    }
    const estoque = textoEstoque(id, necessarioPorMaterial[id] || 0);
    disp.textContent = estoque.texto;
    disp.classList.toggle("falta", estoque.falta);
  }

  if (corpoMat) {
    document.getElementById("btnAddMaterial")?.addEventListener("click", () => {
      corpoMat.appendChild(modeloMat.content.cloneNode(true));
      reindexarMateriais();
      atualizarFicha();
      linhasMat().at(-1).querySelector("select").focus();
    });

    corpoMat.addEventListener("click", (e) => {
      const botao = e.target.closest("[data-remover-mat]");
      if (!botao) return;
      botao.closest("tr").remove();
      reindexarMateriais();
      atualizarFicha();
    });

    corpoMat.addEventListener("change", () => atualizarFicha());
    corpoMat.addEventListener("input", () => atualizarFicha());

    reindexarMateriais();
  }

  // ---------- Início ----------
  reindexar();
  recalcular();
  atualizarEntrega();
})();
