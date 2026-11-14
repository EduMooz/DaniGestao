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

  // ---------- Itens ----------
  const linhas = () => [...corpo.querySelectorAll("tr.item-linha")];

  // Renomeia os campos para Itens[0].Produto, Itens[1].Produto... (o ASP.NET monta a lista assim)
  const reindexar = () => {
    linhas().forEach((tr, i) => {
      tr.querySelectorAll("[data-campo]").forEach((campo) => {
        campo.name = `Itens[${i}].${campo.dataset.campo}`;
      });
    });
  };

  let total = 0;
  const recalcular = () => {
    total = 0;
    linhas().forEach((tr) => {
      const qtd = parseInt(tr.querySelector('[data-campo="Quantidade"]').value, 10) || 0;
      const preco = numero(tr.querySelector('[data-campo="PrecoUnitario"]').value);
      const subtotal = qtd * preco;
      total += subtotal;
      tr.querySelector("[data-subtotal]").textContent = brl(subtotal);
    });
    totalEl.textContent = brl(total);
    atualizarRegra();
  };

  document.getElementById("btnAddItem").addEventListener("click", () => {
    corpo.appendChild(modelo.content.cloneNode(true));
    reindexar();
    recalcular();
    linhas().at(-1).querySelector('[data-campo="Produto"]').focus();
  });

  corpo.addEventListener("click", (e) => {
    const botao = e.target.closest("[data-remover]");
    if (!botao) return;
    const tr = botao.closest("tr");
    if (linhas().length > 1) {
      tr.remove();
    } else {
      // Última linha: só limpa
      tr.querySelectorAll("input").forEach((i) => (i.value = i.dataset.campo === "Quantidade" ? "1" : ""));
    }
    reindexar();
    recalcular();
  });

  corpo.addEventListener("input", (e) => {
    if (e.target.matches("[data-calc]")) recalcular();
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
  form.querySelectorAll("[data-entrega]").forEach((r) => r.addEventListener("change", atualizarEntrega));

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
