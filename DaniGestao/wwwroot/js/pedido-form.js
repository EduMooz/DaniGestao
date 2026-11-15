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
  const detalheTotal = document.getElementById("detalheTotal");
  const avisoStatus = document.getElementById("avisoStatus");
  const jaPago = parseFloat(form.dataset.jaPago || "0") || 0; // pagamentos já registrados (edição)
  const clientes = window.clientesInfo || {};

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

  // Preço padrão dos produtos do catálogo (datalist #produtosCatalogo)
  const precosCatalogo = {};
  document.querySelectorAll("#produtosCatalogo option").forEach((op) => {
    precosCatalogo[op.value.trim().toLowerCase()] = parseFloat(op.dataset.preco || "0");
  });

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
    if (detalheTotal) detalheTotal.textContent = frete > 0 ? `itens ${brl(total)} + frete ${brl(frete)}` : "";
    total += frete;
    totalEl.textContent = brl(total);
    atualizarRegra();
  };

  // Produto do catálogo escolhido → preenche o preço padrão (se o preço estava vazio ou era o do produto anterior)
  const aplicarProdutoCatalogo = (campoProduto) => {
    const card = campoProduto.closest(".item-card");
    const campoPreco = card.querySelector('[data-campo="PrecoBase"]');
    const preco = precosCatalogo[campoProduto.value.trim().toLowerCase()];
    if (preco === undefined) return;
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
      regraBox.innerHTML = `<strong>Atenção:</strong> este cliente não está marcado como recorrente. "Pagar depois" é só para clientes recorrentes.`;
    } else {
      regraBox.innerHTML = `Cliente recorrente: paga <strong>${brl(total)}</strong> depois da entrega.`;
    }
  }
  campoCondicao.addEventListener("change", atualizarRegra);

  // ---------- Aviso: status "Em produção" sem pagamento (cliente não recorrente) ----------
  // Valores do status: 0 = Orçamento, 1 = Elaboração de arte, 2 = Em produção, 3 = Pronto, 4 = Entregue, 5 = Cancelado
  function atualizarAvisoStatus() {
    if (!campoStatus || !avisoStatus) return;
    const status = campoStatus.value;
    const info = clientes[campoCliente.value];
    const condicao = campoCondicao.value;
    const exigido = condicao === "0" ? total : condicao === "1" ? Math.round((total / 2) * 100) / 100 : 0;
    const pago = jaPago + (campoPagamento ? numero(campoPagamento.value) : 0);

    const bloqueia = info && !info.recorrente && status !== "0" && status !== "5" && pago < exigido;
    avisoStatus.innerHTML = bloqueia
      ? `<i class="bi bi-lock-fill me-1"></i> Cliente não recorrente: falta receber <strong>${brl(exigido - pago)}</strong> para salvar como "${campoStatus.options[campoStatus.selectedIndex].text}". Informe o valor recebido ou deixe como Orçamento.`
      : "";
  }
  campoStatus?.addEventListener("change", atualizarAvisoStatus);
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

  // Mostra a unidade (un/kg/m) e quanto tem no estoque; fica vermelho se a quantidade passar do estoque
  const atualizarLinhaMaterial = (tr) => {
    const select = tr.querySelector('[data-campo-mat="MaterialId"]');
    const opcao = select.options[select.selectedIndex];
    const sigla = opcao?.dataset.sigla || "un";
    const estoque = parseFloat(opcao?.dataset.estoque || "0");
    const qtd = numero(tr.querySelector('[data-campo-mat="Quantidade"]').value);
    const disp = tr.querySelector("[data-mat-disponivel]");

    tr.querySelector("[data-mat-sigla]").textContent = sigla;
    if (select.value === "0") {
      disp.textContent = "—";
      disp.classList.remove("falta");
      return;
    }
    const texto = `${estoque.toLocaleString("pt-BR", { maximumFractionDigits: 3 })} ${sigla}`;
    const falta = qtd > estoque;
    disp.textContent = falta ? `${texto} — insuficiente` : texto;
    disp.classList.toggle("falta", falta);
  };

  if (corpoMat) {
    document.getElementById("btnAddMaterial")?.addEventListener("click", () => {
      corpoMat.appendChild(modeloMat.content.cloneNode(true));
      reindexarMateriais();
      const nova = linhasMat().at(-1);
      atualizarLinhaMaterial(nova);
      nova.querySelector("select").focus();
    });

    corpoMat.addEventListener("click", (e) => {
      const botao = e.target.closest("[data-remover-mat]");
      if (!botao) return;
      const tr = botao.closest("tr");
      if (linhasMat().length > 1) {
        tr.remove();
      } else {
        tr.querySelector("select").value = "0";
        tr.querySelector('[data-campo-mat="Quantidade"]').value = "";
        atualizarLinhaMaterial(tr);
      }
      reindexarMateriais();
    });

    corpoMat.addEventListener("change", (e) => {
      const tr = e.target.closest("tr.mat-linha");
      if (tr) atualizarLinhaMaterial(tr);
    });
    corpoMat.addEventListener("input", (e) => {
      const tr = e.target.closest("tr.mat-linha");
      if (tr) atualizarLinhaMaterial(tr);
    });

    reindexarMateriais();
    linhasMat().forEach(atualizarLinhaMaterial);
  }

  // ---------- Início ----------
  reindexar();
  recalcular();
  atualizarEntrega();
})();
