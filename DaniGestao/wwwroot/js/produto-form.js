// =========================================================
// Produto do catálogo: ficha de custo e cálculo do preço
// (mesmas fórmulas da aba "Precificação de Produtos" da planilha da Dani)
// =========================================================
(() => {
  const form = document.getElementById("formProduto");
  if (!form) return;

  const maoMinuto = parseFloat(form.dataset.maoMinuto || "0") || 0;
  const fixoMinuto = parseFloat(form.dataset.fixoMinuto || "0") || 0;
  const cartao = parseFloat(form.dataset.cartao || "0") || 0;
  const produtoNovo = form.dataset.novo === "true";

  const corpo = document.getElementById("fichaMateriais");
  const modelo = document.getElementById("modeloFicha");
  const campoTempo = document.getElementById("campoTempo");
  const campoPecas = document.getElementById("campoPecas");
  const campoLucro = document.getElementById("campoLucro");
  const campoPreco = document.getElementById("campoPreco");
  const el = (id) => document.getElementById(id);

  const brl = (v) => v.toLocaleString("pt-BR", { style: "currency", currency: "BRL" });
  const brlDetalhado = (v) => v.toLocaleString("pt-BR", { style: "currency", currency: "BRL", maximumFractionDigits: 4 });
  const pct = (v) => v.toLocaleString("pt-BR", { maximumFractionDigits: 2 });

  // "1.250,50" → 1250.5 | "92.50" → 92.5 | "92,5" → 92.5
  const numero = (texto) => {
    let v = (texto || "").replace(/\s|R\$/g, "");
    if (v.includes(",")) v = v.replace(/\./g, "").replace(",", ".");
    const n = parseFloat(v);
    return isNaN(n) ? 0 : n;
  };

  // Quantidade com soma (ex.: "100+48+14+8+8" → 178), como a Dani faz na planilha
  const resolverSoma = (campo) => {
    const texto = (campo.value || "").trim();
    if (!texto.includes("+") || !/^[\d\s.,+]+$/.test(texto)) return;
    const total = texto.split("+").reduce((soma, parte) => soma + numero(parte), 0);
    campo.value = total.toLocaleString("pt-BR", { maximumFractionDigits: 4, useGrouping: false });
  };

  const tempoTexto = (min) => {
    if (min <= 0) return "";
    const h = Math.floor(min / 60), m = min % 60;
    return h === 0 ? `${m} min` : m === 0 ? `${h} h` : `${h} h ${m} min`;
  };

  const linhas = () => (corpo ? [...corpo.querySelectorAll("tr.ficha-linha")] : []);

  // Materiais[0].MaterialId, Materiais[0].Quantidade...
  const reindexar = () => {
    linhas().forEach((tr, i) => {
      tr.querySelectorAll("[data-campo-ficha]").forEach((campo) => {
        campo.name = `Materiais[${i}].${campo.dataset.campoFicha}`;
      });
    });
  };

  let sugeridoAtual = 0;
  // Produto novo: o preço acompanha o sugerido até a Dani digitar outro
  let precoEditado = !produtoNovo || numero(campoPreco.value) > 0;

  const recalcular = () => {
    // Materiais
    let materiais = 0;
    linhas().forEach((tr) => {
      const select = tr.querySelector('[data-campo-ficha="MaterialId"]');
      const opcao = select.options[select.selectedIndex];
      const custo = parseFloat(opcao?.dataset.custo || "0") || 0;
      const sigla = opcao?.dataset.sigla || "un";
      const qtd = numero(tr.querySelector('[data-campo-ficha="Quantidade"]').value);
      const total = select.value === "0" ? 0 : custo * qtd;
      materiais += total;
      tr.querySelector("[data-ficha-sigla]").textContent = sigla;
      tr.querySelector("[data-ficha-custo]").textContent = select.value === "0" ? "—" : `${brlDetalhado(custo)}/${sigla}`;
      tr.querySelector("[data-ficha-total]").textContent = select.value === "0" ? "—" : brl(total);
    });
    const totalMateriais = el("totalMateriais");
    if (totalMateriais) totalMateriais.textContent = brl(materiais);

    // Preço (a conta é feita para o que está na ficha: uma peça, ou o lote inteiro)
    const minutos = Math.max(0, parseInt(campoTempo.value, 10) || 0);
    const pecas = Math.max(1, parseInt(campoPecas.value, 10) || 1);
    const lote = pecas > 1;
    const lucro = Math.min(Math.max(numero(campoLucro.value), 0), 95) / 100;
    const salario = minutos * maoMinuto;
    const fixo = minutos * fixoMinuto;
    const custo = salario + fixo + materiais;
    const margem = custo / (1 - lucro) - custo;
    const final = custo + margem;
    const sugerido = final / (1 - Math.min(Math.max(cartao, 0), 95) / 100);
    // Preço aplicado é sempre por unidade: no lote, o sugerido do lote ÷ peças (ex.: R$ 135,51 ÷ 5 = R$ 27,10)
    sugeridoAtual = Math.round((sugerido / pecas) * 100) / 100;

    el("tempoTexto").textContent = tempoTexto(minutos);
    el("vSalario").textContent = brl(salario);
    el("detSalario").textContent = `${minutos} min × ${brlDetalhado(maoMinuto)}`;
    el("vFixo").textContent = brl(fixo);
    el("detFixo").textContent = `${minutos} min × ${brlDetalhado(fixoMinuto)}`;
    el("vMateriais").textContent = brl(materiais);
    el("vCusto").textContent = brl(custo);
    el("detLucro").textContent = `(${pct(lucro * 100)}%)`;
    el("vMargem").textContent = brl(margem);
    el("vFinal").textContent = brl(final);
    el("detCartao").textContent = `com a tarifa bancária: final ÷ ${pct(1 - cartao / 100)}`;
    el("vSugerido").textContent = brl(sugerido);

    // Lote: títulos dizem "do lote" e aparece o quadro "por unidade"
    el("fichaDe").textContent = lote ? `(lote de ${pecas} peças)` : "(uma peça)";
    el("rotuloCusto").textContent = lote ? "Custo total do lote" : "Custo total da peça";
    el("porUnidade").classList.toggle("d-none", !lote);
    el("rotuloPorUnidade").classList.toggle("d-none", !lote);
    if (lote) {
      el("pecasTexto").textContent = `(÷ ${pecas})`;
      el("vUnidCartao").textContent = brl(sugerido / pecas);
      el("vUnidPix").textContent = brl(final / pecas);
    }

    if (!precoEditado) campoPreco.value = sugeridoAtual.toFixed(2).replace(".", ",");
    atualizarAplicado(custo / pecas);
  };

  // Compara o preço aplicado (por unidade) com o sugerido e mostra o markup real (custo também por unidade)
  const atualizarAplicado = (custo) => {
    const aplicado = numero(campoPreco.value);
    const info = el("infoAplicado");
    if (aplicado <= 0) {
      info.textContent = "";
      return;
    }
    const markup = custo > 0 ? (aplicado / custo - 1) * 100 : 0;
    const pix = aplicado * (1 - cartao / 100);
    const abaixo = aplicado < sugeridoAtual - 0.005;
    info.className = "d-block mt-1 " + (abaixo ? "text-atraso fw-bold" : "text-muted-ink");
    info.textContent = (abaixo ? `Abaixo do sugerido (${brl(sugeridoAtual)}). ` : "")
      + `No Pix: ${brl(pix)} · markup real: ${pct(markup)}%`;
  };

  // ---------- Eventos ----------
  if (corpo) {
    el("btnAddMaterialFicha")?.addEventListener("click", () => {
      corpo.appendChild(modelo.content.cloneNode(true));
      reindexar();
      recalcular();
      linhas().at(-1).querySelector("select").focus();
    });

    corpo.addEventListener("click", (e) => {
      const botao = e.target.closest("[data-remover-ficha]");
      if (!botao) return;
      botao.closest("tr").remove();
      reindexar();
      recalcular();
    });

    corpo.addEventListener("change", (e) => {
      if (e.target.matches('[data-campo-ficha="Quantidade"]')) resolverSoma(e.target);
      recalcular();
    });
    corpo.addEventListener("input", (e) => {
      if (e.target.matches('[data-campo-ficha="Quantidade"]')) recalcular();
    });

    // Produto novo começa com uma linha em branco
    if (linhas().length === 0) corpo.appendChild(modelo.content.cloneNode(true));
  }

  [campoTempo, campoPecas, campoLucro].forEach((c) => c.addEventListener("input", recalcular));
  campoPreco.addEventListener("input", () => {
    precoEditado = true;
    recalcular();
  });
  el("btnUsarSugerido").addEventListener("click", () => {
    campoPreco.value = sugeridoAtual.toFixed(2).replace(".", ",");
    precoEditado = true;
    recalcular();
  });

  form.addEventListener("submit", () => {
    linhas().forEach((tr) => resolverSoma(tr.querySelector('[data-campo-ficha="Quantidade"]')));
    reindexar();
  });

  reindexar();
  recalcular();
})();
